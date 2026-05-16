using System.Security.Cryptography;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for computing and verifying SHA256 hashes of files and streams.
/// Supports incremental hashing during stream processing for efficiency.
/// </summary>
public class HashVerificationService
{
    /// <summary>
    /// Computes the SHA256 hash of a stream asynchronously.
    /// Hash is computed incrementally as the stream is read, making it efficient for large files.
    /// </summary>
    /// <param name="stream">The stream to hash. Reading starts from the current position.</param>
    /// <returns>The SHA256 hash as a lowercase hexadecimal string (64 characters).</returns>
    public async Task<string> ComputeSha256Async(Stream stream)
    {
        using var sha256 = SHA256.Create();
        
        var buffer = new byte[8192];
        int bytesRead;

        while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
        }

        sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);

        return BitConverter.ToString(sha256.Hash!)
            .Replace("-", "")
            .ToLowerInvariant();
    }

    /// <summary>
    /// Verifies that a file's SHA256 hash matches the expected hash.
    /// </summary>
    /// <param name="filePath">The path to the file to verify.</param>
    /// <param name="expectedHash">The expected SHA256 hash as a lowercase hexadecimal string.</param>
    /// <returns>True if the file's hash matches the expected hash; false otherwise or if the file doesn't exist.</returns>
    public async Task<bool> VerifyHashAsync(string filePath, string expectedHash)
    {
        if (!File.Exists(filePath))
            return false;

        try
        {
            await using var fileStream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 8192,
                useAsync: true);

            var actualHash = await ComputeSha256Async(fileStream);
            return actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
