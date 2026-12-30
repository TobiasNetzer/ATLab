using System;
using System.IO;
using System.Text;

namespace ATLab.Pcb.Files;

/// <summary>Replaces a file only after the new content is completely written, so a crash or a full disk keeps the old one.</summary>
public static class AtomicFile
{
    public static void WriteAllText(string path, string text) => Write(path, temp =>
    {
        using var stream = new FileStream(temp, FileMode.Create, FileAccess.Write);
        stream.Write(new UTF8Encoding(false).GetBytes(text));
        stream.Flush(flushToDisk: true);
    });

    /// <param name="path">The file to replace.</param>
    /// <param name="writeTo">Writes the content to the temporary file it is given.</param>
    public static void Write(string path, Action<string> writeTo)
    {
        var temp = path + ".tmp";
        try
        {
            writeTo(temp);
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The original error is the one that matters
            }

            throw;
        }
    }
}
