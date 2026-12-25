using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ATLab.Results.Database;

/// <summary>
/// SQLite database that collects the results of many runs. It holds the same data as the JSON test result files, with
/// the same names (in snake_case) and enum spelling.
/// </summary>
public sealed partial class ResultDatabase
{
    /// <summary>Suggested name for a new database.</summary>
    public const string DefaultFileName = "ATLab-Results.db";

    /// <summary>Stored in the file header (PRAGMA application_id) to recognize ATLab's databases.</summary>
    public const int ApplicationId = 0xA71AB;

    /// <summary>Stored in the file header (PRAGMA user_version). Increase it together with a migration.</summary>
    public const int CurrentSchemaVersion = 1;

    // How long to wait while another program (e.g. a database browser) has the database locked
    private const int LockTimeoutSeconds = 10;

    // start_time keeps the UTC offset of the station like the JSON file; start_time_utc is for sorting and filtering.
    // step_results.position is the execution order, as a step can run several times in one run.
    private const string Schema =
        """
        CREATE TABLE runs (
            id                  INTEGER PRIMARY KEY,
            serial_number       TEXT,
            start_time          TEXT    NOT NULL,
            start_time_utc      TEXT    NOT NULL,
            duration_seconds    REAL    NOT NULL,
            overall_result      TEXT    NOT NULL,
            failed_steps        INTEGER NOT NULL,
            operator            TEXT,
            station             TEXT,
            run_mode            TEXT    NOT NULL,
            loop_index          INTEGER,
            project_name        TEXT,
            project_file_hash   TEXT,
            has_unsaved_changes INTEGER NOT NULL,
            atlab_version       TEXT,
            device_name         TEXT,
            revision            TEXT,
            variant             TEXT,
            part_number         TEXT,
            hardware_name       TEXT,
            hardware_serial_number    TEXT,
            hardware_firmware_version TEXT,
            is_simulator        INTEGER NOT NULL,
            notes               TEXT
        );
        CREATE INDEX ix_runs_serial_number ON runs (serial_number);
        CREATE INDEX ix_runs_start_time_utc ON runs (start_time_utc);

        CREATE TABLE run_equipment (
            run_id         INTEGER NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
            position       INTEGER NOT NULL,
            name           TEXT    NOT NULL,
            identification TEXT,
            PRIMARY KEY (run_id, position)
        ) WITHOUT ROWID;

        CREATE TABLE step_results (
            run_id            INTEGER NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
            position          INTEGER NOT NULL,
            module_id         TEXT    NOT NULL,
            module            TEXT    NOT NULL,
            step_id           TEXT    NOT NULL,
            number            INTEGER NOT NULL,
            name              TEXT    NOT NULL,
            lower_limit       REAL,
            upper_limit       REAL,
            unit              TEXT    NOT NULL,
            status            TEXT    NOT NULL,
            value             REAL,
            deviation_percent REAL,
            result            TEXT    NOT NULL,
            details           TEXT,
            PRIMARY KEY (run_id, position)
        ) WITHOUT ROWID;
        CREATE INDEX ix_step_results_step_id ON step_results (step_id);
        """;

    private const string NotAResultDatabase = "The file is not an ATLab result database.";

    private readonly string _filePath;

    public ResultDatabase(string filePath)
    {
        _filePath = filePath;
    }

    private string ConnectionString(SqliteOpenMode mode) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = _filePath,
            Mode = mode,
            ForeignKeys = true,
            DefaultTimeout = LockTimeoutSeconds,
            // Closes the file after every run, so it can be copied or moved while ATLab is running
            Pooling = false
        }.ToString();

    /// <summary>
    /// Adds one run with its equipment and steps, all or nothing. Creates the database if it does not exist.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is another database or was written by a newer ATLab.</exception>
    /// <exception cref="SqliteException">The database cannot be opened, is locked or is damaged.</exception>
    public void AddRun(TestResultFile file)
    {
        using var connection = new SqliteConnection(ConnectionString(SqliteOpenMode.ReadWriteCreate));
        connection.Open();

        // Takes the write lock at once, so two programs cannot both create the tables
        using var transaction = connection.BeginTransaction();

        EnsureSchema(connection, transaction);

        var runId = InsertRun(connection, transaction, file);
        InsertEquipment(connection, transaction, runId, file);
        InsertSteps(connection, transaction, runId, file);

        transaction.Commit();
    }

    /// <summary>False if the database is empty or of another program.</summary>
    /// <exception cref="InvalidDataException">The database was written by a newer ATLab.</exception>
    private static bool IsResultDatabase(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (QueryNumber(connection, transaction, "PRAGMA application_id") != ApplicationId)
            return false;

        var version = QueryNumber(connection, transaction, "PRAGMA user_version");
        if (version > CurrentSchemaVersion)
            throw new InvalidDataException(
                $"Database version {version} is newer than the supported version {CurrentSchemaVersion}.");
        return true;
    }

    private static void EnsureSchema(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (IsResultDatabase(connection, transaction))
            return;

        var isEmpty = QueryNumber(connection, transaction, "PRAGMA application_id") == 0 &&
                      QueryNumber(connection, transaction, "PRAGMA user_version") == 0 &&
                      QueryNumber(connection, transaction, "SELECT COUNT(*) FROM sqlite_master") == 0;
        if (!isEmpty)
            throw new InvalidDataException(NotAResultDatabase);

        using var command = CreateCommand(connection, transaction,
            $"{Schema}\nPRAGMA application_id = {ApplicationId};\nPRAGMA user_version = {CurrentSchemaVersion};");
        command.ExecuteNonQuery();
    }

    private static long InsertRun(SqliteConnection connection, SqliteTransaction transaction, TestResultFile file)
    {
        using var command = CreateCommand(connection, transaction,
            """
            INSERT INTO runs (
                serial_number, start_time, start_time_utc, duration_seconds, overall_result, failed_steps, operator,
                station, run_mode, loop_index, project_name, project_file_hash, has_unsaved_changes, atlab_version,
                device_name, revision, variant, part_number, hardware_name, hardware_serial_number,
                hardware_firmware_version, is_simulator, notes)
            VALUES (
                $serialNumber, $startTime, $startTimeUtc, $duration, $overallResult, $failedSteps, $operator,
                $station, $runMode, $loopIndex, $projectName, $fileHash, $hasUnsavedChanges, $atlabVersion,
                $deviceName, $revision, $variant, $partNumber, $hardwareName, $hardwareSerialNumber,
                $hardwareFirmwareVersion, $isSimulator, $notes)
            RETURNING id
            """);

        var (run, project, dut, hardware) = (file.Run, file.Project, file.DeviceUnderTest, file.TestHardware);

        Add(command, "$serialNumber", run.SerialNumber);
        Add(command, "$startTime", run.StartTime.ToString("O", CultureInfo.InvariantCulture));
        Add(command, "$startTimeUtc",
            run.StartTime.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        Add(command, "$duration", run.DurationSeconds);
        Add(command, "$overallResult", run.OverallResult.ToString());
        Add(command, "$failedSteps", run.FailedSteps);
        Add(command, "$operator", run.Operator);
        Add(command, "$station", run.Station);
        Add(command, "$runMode", run.RunMode.ToString());
        Add(command, "$loopIndex", run.LoopIndex);
        Add(command, "$projectName", project.Name);
        Add(command, "$fileHash", project.FileHash);
        Add(command, "$hasUnsavedChanges", project.HasUnsavedChanges);
        Add(command, "$atlabVersion", project.AtlabVersion);
        Add(command, "$deviceName", dut.DeviceName);
        Add(command, "$revision", dut.Revision);
        Add(command, "$variant", dut.Variant);
        Add(command, "$partNumber", dut.PartNumber);
        Add(command, "$hardwareName", hardware.Name);
        Add(command, "$hardwareSerialNumber", hardware.SerialNumber);
        Add(command, "$hardwareFirmwareVersion", hardware.FirmwareVersion);
        Add(command, "$isSimulator", hardware.IsSimulator);
        Add(command, "$notes", file.Notes);

        return (long)command.ExecuteScalar()!;
    }

    private static void InsertEquipment(
        SqliteConnection connection, SqliteTransaction transaction, long runId, TestResultFile file)
    {
        for (var i = 0; i < file.TestEquipment.Count; i++)
        {
            using var command = CreateCommand(connection, transaction,
                """
                INSERT INTO run_equipment (run_id, position, name, identification)
                VALUES ($runId, $position, $name, $identification)
                """);

            Add(command, "$runId", runId);
            Add(command, "$position", i + 1);
            Add(command, "$name", file.TestEquipment[i].Name);
            Add(command, "$identification", file.TestEquipment[i].Identification);
            command.ExecuteNonQuery();
        }
    }

    private static void InsertSteps(
        SqliteConnection connection, SqliteTransaction transaction, long runId, TestResultFile file)
    {
        for (var i = 0; i < file.Steps.Count; i++)
        {
            var step = file.Steps[i];

            using var command = CreateCommand(connection, transaction,
                """
                INSERT INTO step_results (
                    run_id, position, module_id, module, step_id, number, name, lower_limit, upper_limit, unit, status,
                    value, deviation_percent, result, details)
                VALUES (
                    $runId, $position, $moduleId, $module, $stepId, $number, $name, $lowerLimit, $upperLimit, $unit,
                    $status, $value, $deviation, $result, $details)
                """);

            Add(command, "$runId", runId);
            Add(command, "$position", i + 1);
            Add(command, "$moduleId", step.ModuleId);
            Add(command, "$module", step.Module);
            Add(command, "$stepId", step.StepId);
            Add(command, "$number", step.Number);
            Add(command, "$name", step.Name);
            Add(command, "$lowerLimit", step.LowerLimit);
            Add(command, "$upperLimit", step.UpperLimit);
            Add(command, "$unit", step.Unit);
            Add(command, "$status", step.Status.ToString());
            Add(command, "$value", step.Value);
            Add(command, "$deviation", step.DeviationPercent);
            Add(command, "$result", step.Result.ToString());
            // JSON array, readable in SQL with json_each
            Add(command, "$details", step.Details is null ? null : JsonSerializer.Serialize(step.Details, DetailsOptions));
            command.ExecuteNonQuery();
        }
    }

    // Keeps characters like Ω and ° readable instead of escaping them
    private static readonly JsonSerializerOptions DetailsOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static SqliteCommand CreateCommand(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    private static long QueryNumber(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = CreateCommand(connection, transaction, sql);
        return (long)command.ExecuteScalar()!;
    }

    private static void Add(SqliteCommand command, string name, object? value) =>
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);
}
