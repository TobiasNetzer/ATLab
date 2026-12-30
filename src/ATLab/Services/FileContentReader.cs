using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>Reads files for the File evaluation source.</summary>
public class FileContentReader : IFileContentReader
{
    public async Task<OperationResult<byte[]>> ReadAsync(string path, CancellationToken token = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return OperationResult<byte[]>.Failure("File path is empty.");
            }

            if (!File.Exists(path))
            {
                return OperationResult<byte[]>.Failure($"File not found: {path}");
            }

            // Another program may still write to the file, e.g. a log
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize: 4096, useAsync: true);
            using var content = new MemoryStream();
            await file.CopyToAsync(content, token);
            return OperationResult<byte[]>.Success(content.ToArray());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return OperationResult<byte[]>.Failure($"Error reading file: {ex.Message}");
        }
    }
}
