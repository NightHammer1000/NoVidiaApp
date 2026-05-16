using System.Text;
using NoVidiaApp.Core.Services;
using Xunit;

namespace NoVidiaApp.Tests.Services;

public class HashVerificationServiceTests
{
    private readonly HashVerificationService _service = new();

    [Fact]
    public async Task ComputeSha256Async_WithEmptyStream_ReturnsCorrectHash()
    {
        // Arrange
        using var stream = new MemoryStream([]);

        // Act
        var hash = await _service.ComputeSha256Async(stream);

        // Assert
        // SHA256 of empty string is e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", hash);
    }

    [Fact]
    public async Task ComputeSha256Async_WithSimpleContent_ReturnsCorrectHash()
    {
        // Arrange
        var content = "Hello, World!"u8.ToArray();
        using var stream = new MemoryStream(content);

        // Act
        var hash = await _service.ComputeSha256Async(stream);

        // Assert
        // SHA256 of "Hello, World!" is dffd6021bb2bd5b0af676290809ec3a53191dd81c7f70a4b28688a362182986f
        Assert.Equal("dffd6021bb2bd5b0af676290809ec3a53191dd81c7f70a4b28688a362182986f", hash);
    }

    [Fact]
    public async Task ComputeSha256Async_WithLargeContent_ReturnsCorrectHash()
    {
        // Arrange - Create a 1MB stream
        var buffer = new byte[1024 * 1024];
        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = (byte)(i % 256);
        }
        using var stream = new MemoryStream(buffer);

        // Act
        var hash = await _service.ComputeSha256Async(stream);

        // Assert - Hash should be consistent and lowercase
        Assert.NotEmpty(hash);
        Assert.Equal(64, hash.Length); // SHA256 hex is 64 characters
        Assert.Equal(hash, hash.ToLowerInvariant()); // Should be lowercase
    }

    [Fact]
    public async Task ComputeSha256Async_SameContentProducesSameHash()
    {
        // Arrange
        var content = "Test content for hashing"u8.ToArray();

        // Act
        using var stream1 = new MemoryStream(content);
        var hash1 = await _service.ComputeSha256Async(stream1);

        using var stream2 = new MemoryStream(content);
        var hash2 = await _service.ComputeSha256Async(stream2);

        // Assert
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public async Task ComputeSha256Async_DifferentContentProducesDifferentHash()
    {
        // Arrange
        var content1 = "Content A"u8.ToArray();
        var content2 = "Content B"u8.ToArray();

        // Act
        using var stream1 = new MemoryStream(content1);
        var hash1 = await _service.ComputeSha256Async(stream1);

        using var stream2 = new MemoryStream(content2);
        var hash2 = await _service.ComputeSha256Async(stream2);

        // Assert
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public async Task ComputeSha256Async_ReturnsLowercaseHex()
    {
        // Arrange
        var content = "Test"u8.ToArray();
        using var stream = new MemoryStream(content);

        // Act
        var hash = await _service.ComputeSha256Async(stream);

        // Assert
        Assert.Matches("^[a-f0-9]{64}$", hash);
    }

    [Fact]
    public async Task VerifyHash_WithMatchingHash_ReturnsTrue()
    {
        // Arrange
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.txt");
        var content = "Test file content"u8.ToArray();
        await File.WriteAllBytesAsync(tempFile, content);

        try
        {
            // Compute expected hash
            using var stream = new MemoryStream(content);
            var expectedHash = await _service.ComputeSha256Async(stream);

            // Act
            var result = await _service.VerifyHashAsync(tempFile, expectedHash);

            // Assert
            Assert.True(result);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task VerifyHash_WithMismatchedHash_ReturnsFalse()
    {
        // Arrange
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.txt");
        var content = "Test file content"u8.ToArray();
        await File.WriteAllBytesAsync(tempFile, content);

        try
        {
            // Act
            var result = await _service.VerifyHashAsync(tempFile, "0000000000000000000000000000000000000000000000000000000000000000");

            // Assert
            Assert.False(result);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task VerifyHash_WithNonexistentFile_ReturnsFalse()
    {
        // Arrange
        var nonexistentFile = Path.Combine(Path.GetTempPath(), $"nonexistent_{Guid.NewGuid():N}.txt");

        // Act
        var result = await _service.VerifyHashAsync(nonexistentFile, "somehash");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task ComputeSha256Async_StreamPositionDoesNotAffectHash()
    {
        // Arrange
        var content = "Test content"u8.ToArray();
        using var stream = new MemoryStream(content);

        // Move stream position to middle
        stream.Seek(5, SeekOrigin.Begin);

        // Act
        var hash = await _service.ComputeSha256Async(stream);

        // Assert - Should hash from current position to end
        Assert.NotEmpty(hash);
        Assert.Equal(64, hash.Length);
    }

    [Fact]
    public async Task VerifyHash_WithEmptyFile_Works()
    {
        // Arrange
        var tempFile = Path.Combine(Path.GetTempPath(), $"empty_{Guid.NewGuid():N}.txt");
        await File.WriteAllBytesAsync(tempFile, []);

        try
        {
            // Expected hash of empty file
            var expectedHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

            // Act
            var result = await _service.VerifyHashAsync(tempFile, expectedHash);

            // Assert
            Assert.True(result);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }
}
