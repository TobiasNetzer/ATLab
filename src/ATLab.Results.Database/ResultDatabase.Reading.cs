using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Microsoft.Data.Sqlite;

namespace ATLab.Results.Database;

public sealed partial class ResultDatabase
{
    // A read lock keeps ATLab from adding a run, and ATLab gives up after LockTimeoutSeconds. Reading in small parts
    // holds the lock only for milliseconds, however large the database is.
    private const int RunsPerRead = 200;

    private static ReadOnlySpan<byte> FileHeader => "SQLite format 3\0"u8;

    /// <summary>True if the file is an SQLite database, regardless of its extension.</summary>
    public static bool IsDatabaseFile(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Span<byte> header = stackalloc byte[FileHeader.Length];
        return stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length &&
               header.SequenceEqual(FileHeader);
    }

    /// <summary>
    /// Reads all runs in the order they were added. The database is opened read-only; ATLab can add runs meanwhile.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The file is another database, was written by a newer ATLab or contains invalid values.
    /// </exception>
    /// <exception cref="SqliteException">The database cannot be opened, is locked or is damaged.</exception>
    public IReadOnlyList<TestResultFile> ReadRuns(CancellationToken cancellationToken = default)
    {
        using var connection = new SqliteConnection(ConnectionString(SqliteOpenMode.ReadOnly));
        connection.Open();

        var runs = new List<TestResultFile>();
        var strings = new StringPool();
        long lastId = 0;

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Deferred: only a read lock, held until the end of this part
                using var transaction = connection.BeginTransaction(deferred: true);

                if (!IsResultDatabase(connection, transaction))
                    throw new InvalidDataException(NotAResultDatabase);

                var part = ReadRunRows(connection, transaction, lastId, strings);
                if (part.Count == 0)
                    return runs;

                var firstId = part[0].Id;
                lastId = part[^1].Id;
                var equipment = ReadEquipment(connection, transaction, firstId, lastId, strings);
                var steps = ReadSteps(connection, transaction, firstId, lastId, strings);

                runs.AddRange(part.Select(r => r.File with
                {
                    TestEquipment = equipment.GetValueOrDefault(r.Id) ?? [],
                    Steps = steps.GetValueOrDefault(r.Id) ?? []
                }));
            }
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException or JsonException)
        {
            // SQLite accepts any type in any column, e.g. after a manual edit
            throw new InvalidDataException($"The database contains an invalid value. {ex.Message}", ex);
        }
    }

    private static List<(long Id, TestResultFile File)> ReadRunRows(
        SqliteConnection connection, SqliteTransaction transaction, long afterId, StringPool strings)
    {
        using var command = CreateCommand(connection, transaction,
            """
            SELECT id, serial_number, start_time, duration_seconds, overall_result, failed_steps, operator, station,
                   run_mode, loop_index, project_name, project_file_hash, has_unsaved_changes, atlab_version,
                   device_name, revision, variant, part_number, hardware_name, hardware_serial_number,
                   hardware_firmware_version, is_simulator, notes
            FROM runs
            WHERE id > $afterId
            ORDER BY id
            LIMIT $count
            """);
        Add(command, "$afterId", afterId);
        Add(command, "$count", RunsPerRead);

        using var reader = command.ExecuteReader();
        var rows = new List<(long, TestResultFile)>();

        while (reader.Read())
        {
            rows.Add((reader.GetInt64(0), new TestResultFile
            {
                Run = new TestRunMetadata
                {
                    SerialNumber = strings.GetOrNull(reader, 1),
                    StartTime = DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                    DurationSeconds = reader.GetDouble(3),
                    OverallResult = GetEnum<TestVerdict>(reader, 4),
                    FailedSteps = reader.GetInt32(5),
                    Operator = strings.GetOrNull(reader, 6),
                    Station = strings.GetOrNull(reader, 7),
                    RunMode = GetEnum<TestRunMode>(reader, 8),
                    LoopIndex = reader.IsDBNull(9) ? null : reader.GetInt32(9)
                },
                Project = new TestProjectMetadata
                {
                    Name = strings.GetOrNull(reader, 10),
                    FileHash = strings.GetOrNull(reader, 11),
                    HasUnsavedChanges = reader.GetBoolean(12),
                    AtlabVersion = strings.GetOrNull(reader, 13)
                },
                DeviceUnderTest = new DeviceUnderTestMetadata
                {
                    DeviceName = strings.GetOrNull(reader, 14),
                    Revision = strings.GetOrNull(reader, 15),
                    Variant = strings.GetOrNull(reader, 16),
                    PartNumber = strings.GetOrNull(reader, 17)
                },
                TestHardware = new TestHardwareMetadata
                {
                    Name = strings.GetOrNull(reader, 18),
                    SerialNumber = strings.GetOrNull(reader, 19),
                    FirmwareVersion = strings.GetOrNull(reader, 20),
                    IsSimulator = reader.GetBoolean(21)
                },
                Notes = strings.GetOrNull(reader, 22)
            }));
        }

        return rows;
    }

    private static Dictionary<long, List<TestEquipmentMetadata>> ReadEquipment(
        SqliteConnection connection, SqliteTransaction transaction, long firstId, long lastId, StringPool strings)
    {
        using var command = CreateCommand(connection, transaction,
            """
            SELECT run_id, name, identification
            FROM run_equipment
            WHERE run_id BETWEEN $firstId AND $lastId
            ORDER BY run_id, position
            """);

        return ReadByRun(command, firstId, lastId, reader => new TestEquipmentMetadata
        {
            Name = strings.Get(reader, 1),
            Identification = strings.GetOrNull(reader, 2)
        });
    }

    private static Dictionary<long, List<TestStepResult>> ReadSteps(
        SqliteConnection connection, SqliteTransaction transaction, long firstId, long lastId, StringPool strings)
    {
        using var command = CreateCommand(connection, transaction,
            """
            SELECT run_id, module_id, module, step_id, number, name, lower_limit, upper_limit, unit, status, value,
                   deviation_percent, result, details
            FROM step_results
            WHERE run_id BETWEEN $firstId AND $lastId
            ORDER BY run_id, position
            """);

        return ReadByRun(command, firstId, lastId, reader => new TestStepResult
        {
            ModuleId = strings.Get(reader, 1),
            Module = strings.Get(reader, 2),
            StepId = strings.Get(reader, 3),
            Number = reader.GetInt32(4),
            Name = strings.Get(reader, 5),
            LowerLimit = GetDoubleOrNull(reader, 6),
            UpperLimit = GetDoubleOrNull(reader, 7),
            Unit = strings.Get(reader, 8),
            Status = GetEnum<TestValueStatus>(reader, 9),
            Value = GetDoubleOrNull(reader, 10),
            DeviationPercent = GetDoubleOrNull(reader, 11),
            Result = GetEnum<TestVerdict>(reader, 12),
            Details = reader.IsDBNull(13) ? null : JsonSerializer.Deserialize<List<string>>(reader.GetString(13))
        });
    }

    /// <summary>Reads the rows of a range of runs, grouped by the run ID in the first column.</summary>
    private static Dictionary<long, List<T>> ReadByRun<T>(
        SqliteCommand command, long firstId, long lastId, Func<SqliteDataReader, T> read)
    {
        Add(command, "$firstId", firstId);
        Add(command, "$lastId", lastId);

        using var reader = command.ExecuteReader();
        var rows = new Dictionary<long, List<T>>();

        while (reader.Read())
        {
            var runId = reader.GetInt64(0);
            if (!rows.TryGetValue(runId, out var list))
                rows[runId] = list = [];
            list.Add(read(reader));
        }

        return rows;
    }

    private static double? GetDoubleOrNull(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : reader.GetDouble(column);

    private static T GetEnum<T>(SqliteDataReader reader, int column) where T : struct, Enum
    {
        var text = reader.GetString(column);
        return Enum.TryParse<T>(text, out var value) && Enum.IsDefined(value)
            ? value
            : throw new InvalidDataException($"The database contains an unknown value '{text}' in '{reader.GetName(column)}'.");
    }

    /// <summary>Keeps one copy of names, IDs and units, which repeat in every run, to save memory.</summary>
    private sealed class StringPool
    {
        private readonly Dictionary<string, string> _strings = new(StringComparer.Ordinal);

        public string? GetOrNull(SqliteDataReader reader, int column) =>
            reader.IsDBNull(column) ? null : Get(reader, column);

        public string Get(SqliteDataReader reader, int column)
        {
            var text = reader.GetString(column);
            if (_strings.TryGetValue(text, out var known))
                return known;

            _strings[text] = text;
            return text;
        }
    }
}
