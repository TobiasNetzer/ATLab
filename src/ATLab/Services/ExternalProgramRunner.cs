using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Runs External Program steps: either waits for the exit code or captures the output and evaluates it like a
/// device response.
/// </summary>
public sealed class ExternalProgramRunner : IExternalProgramRunner
{
    private const int RemainingOutputMs = 1000;

    private static readonly string[] WindowsProgramExtensions = [".com", ".exe", ".bat", ".cmd"];

    public async Task<OperationResult<double>> RunAsync(
        ExternalProgram externalProgram,
        string? projectDirectory = null,
        CancellationToken cancellationToken = default,
        List<CustomVariable>? runtimeVariables = null,
        ResponseMask? mask = null)
    {
        try
        {
            var parsedCommand = CommandProcessor.CompileToString(externalProgram.Command, runtimeVariables, isCommand: true);
            ParseExeAndArgs(parsedCommand, out var exe, out var args);
            if (string.IsNullOrWhiteSpace(exe))
                return OperationResult<double>.Failure("No program is given in the command.");

            var workingDirectory = string.IsNullOrEmpty(projectDirectory) ? AppContext.BaseDirectory : projectDirectory;
            var psi = new ProcessStartInfo
            {
                FileName = FindInFolder(exe, workingDirectory) ?? exe,
                Arguments = args,
                WorkingDirectory = workingDirectory
            };

            if (externalProgram.EvaluateOutput)
                return await RunAndEvaluateOutputAsync(psi, mask, cancellationToken);

            // On Windows, ShellExecute gives console programs their own window and resolves registered App Paths
            psi.UseShellExecute = OperatingSystem.IsWindows();

            using var process = Process.Start(psi);
            if (process is null)
                return OperationResult<double>.Failure("Failed to start process.");

            await WaitForExitAsync(process, cancellationToken);
            return OperationResult<double>.Success(process.ExitCode);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return OperationResult<double>.Failure(ex.Message);
        }
    }
    
    private static async Task<OperationResult<double>> RunAndEvaluateOutputAsync(
        ProcessStartInfo psi,
        ResponseMask? mask,
        CancellationToken cancellationToken)
    {
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;

        using var process = Process.Start(psi);
        if (process is null)
            return OperationResult<double>.Failure("Failed to start process.");

        // Read raw bytes so binary response masks work on the output as well
        using var stdout = new MemoryStream();
        using var stderrBytes = new MemoryStream();
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var readTask = Task.WhenAll(
            process.StandardOutput.BaseStream.CopyToAsync(stdout, reading.Token),
            process.StandardError.BaseStream.CopyToAsync(stderrBytes, reading.Token));

        await WaitForExitAsync(process, cancellationToken);

        // Programs left running in the background keep the output open; what the program itself wrote is there already
        reading.CancelAfter(RemainingOutputMs);
        try
        {
            await readTask;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }

        var stderr = NumberHelper.Shorten(
            process.StandardError.CurrentEncoding.GetString(stderrBytes.ToArray()).Trim(), 1000);

        if (process.ExitCode != 0)
            return OperationResult<double>.Failure(string.IsNullOrEmpty(stderr)
                ? $"Process exited with code {process.ExitCode}."
                : $"Process exited with code {process.ExitCode}: {stderr}");

        var processed = ResponseProcessor.Process(stdout.ToArray(), mask).Trim();

        return NumberHelper.TryParseDecimal(processed, out var result)
            ? OperationResult<double>.Success(result)
            : OperationResult<double>.Failure($"Failed to parse process output to double: {NumberHelper.Shorten(processed)}");
    }
    
    /// <summary>
    /// The program in the project folder, or null if it is not there. Windows would only look there when the program
    /// gets its own window.
    /// </summary>
    private static string? FindInFolder(string exe, string folder)
    {
        if (Path.IsPathRooted(exe))
            return null;

        var path = Path.GetFullPath(Path.Combine(folder, exe));
        if (!OperatingSystem.IsWindows())
            return File.Exists(path) ? path : null;

        // Windows runs "tool" as tool.exe, a file without extension is no program
        string[] names = [.. WindowsProgramExtensions.Select(extension => path + extension)];
        if (Path.HasExtension(path))
            names = [path, .. names];

        return names.FirstOrDefault(File.Exists);
    }

    private static async Task WaitForExitAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch
            {
                // process already gone or not accessible
            }

            throw;
        }
    }

    private static void ParseExeAndArgs(string command, out string exe, out string args)
    {
        command = command.Trim();

        if (command.StartsWith("\""))
        {
            var endQuote = command.IndexOf('"', 1);
            if (endQuote < 0)
            {
                exe = command.Trim('"');
                args = "";
                return;
            }

            exe = command.Substring(1, endQuote - 1);
            args = command.Substring(endQuote + 1).Trim();
        }
        else
        {
            var parts = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            exe = parts.Length > 0 ? parts[0] : "";
            args = parts.Length > 1 ? parts[1] : "";
        }
    }
}