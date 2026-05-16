using NoVidiaApp.Core.Services.GameScanners;

namespace NoVidiaApp.Tests.Services;

/// <summary>
/// Tests for <see cref="GameScannerHelpers"/> path normalization and matching helpers.
/// </summary>
public sealed class GameScannerHelpersTests
{
    #region NormalizePath Tests

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.NormalizePath"/> correctly converts forward slashes
    /// to backslashes and trims any trailing slashes from the path.
    /// </summary>
    /// <param name="input">The raw path input to normalize.</param>
    /// <param name="expected">The expected normalized path.</param>
    [Theory]
    [InlineData(@"C:\Games\Test", @"C:\Games\Test")]
    [InlineData(@"C:/Games/Test", @"C:\Games\Test")]
    [InlineData(@"C:\Games\Test\", @"C:\Games\Test")]
    [InlineData(@"C:/Games/Test/", @"C:\Games\Test")]
    [InlineData(@"C:\Games\Test\\", @"C:\Games\Test")]
    public void NormalizePath_ConvertsForwardSlashesAndTrimsTrailing(string input, string expected)
    {
        // Act
        var result = GameScannerHelpers.NormalizePath(input);

        // Assert
        Assert.Equal(expected, result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.NormalizePath"/> returns an empty string
    /// when provided with an empty input string.
    /// </summary>
    [Fact]
    public void NormalizePath_EmptyString_ReturnsEmpty()
    {
        // Act
        var result = GameScannerHelpers.NormalizePath("");

        // Assert
        Assert.Equal("", result);
    }

    #endregion

    #region NormalizeForComparison Tests

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.NormalizeForComparison"/> removes special characters,
    /// spaces, and converts the string to lowercase for fuzzy matching.
    /// </summary>
    /// <param name="input">The game name or string to normalize.</param>
    /// <param name="expected">The expected normalized string.</param>
    [Theory]
    [InlineData("Cyberpunk 2077", "cyberpunk2077")]
    [InlineData("The Witcher 3: Wild Hunt", "thewitcher3wildhunt")]
    [InlineData("Red Dead Redemption 2", "reddeadredemption2")]
    [InlineData("DOOM Eternal", "doometernal")]
    [InlineData("Tom Clancy's Rainbow Six Siege", "tomclancysrainbowsixsiege")]
    [InlineData("Half-Life 2", "halflife2")]
    [InlineData("Counter_Strike_2", "counterstrike2")]
    public void NormalizeForComparison_RemovesSpecialCharsAndLowercase(string input, string expected)
    {
        // Act
        var result = GameScannerHelpers.NormalizeForComparison(input);

        // Assert
        Assert.Equal(expected, result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.NormalizeForComparison"/> returns an empty string
    /// when provided with an empty input string.
    /// </summary>
    [Fact]
    public void NormalizeForComparison_EmptyString_ReturnsEmpty()
    {
        // Act
        var result = GameScannerHelpers.NormalizeForComparison("");

        // Assert
        Assert.Equal("", result);
    }

    #endregion

    #region FindMatchingExecutable Tests

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FindMatchingExecutable"/> successfully finds
    /// an executable when its name matches the normalized game name.
    /// </summary>
    [Fact]
    public void FindMatchingExecutable_WhenExeMatchesGameName_ReturnsMatch()
    {
        // Arrange
        var executables = new[]
        {
            @"C:\Games\Cyberpunk2077\bin\x64\Cyberpunk2077.exe",
            @"C:\Games\Cyberpunk2077\REDprelauncher.exe",
            @"C:\Games\Cyberpunk2077\unins000.exe"
        };
        var gameName = "Cyberpunk 2077";

        // Act
        var result = GameScannerHelpers.FindMatchingExecutable(executables, gameName);

        // Assert
        Assert.NotNull(result);
        Assert.Contains("Cyberpunk2077.exe", result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FindMatchingExecutable"/> finds a match
    /// when the game name contains the executable name after normalization.
    /// </summary>
    [Fact]
    public void FindMatchingExecutable_WhenGameNameContainsExeName_ReturnsMatch()
    {
        // Arrange - The implementation checks if normalized names contain each other
        // "witcher3" contains "witcher" and vice versa
        var executables = new[]
        {
            @"C:\Games\Witcher3\witcher3.exe",
            @"C:\Games\Witcher3\launcher.exe"
        };
        var gameName = "The Witcher 3: Wild Hunt";

        // Act
        var result = GameScannerHelpers.FindMatchingExecutable(executables, gameName);

        // Assert
        Assert.NotNull(result);
        Assert.Contains("witcher3.exe", result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FindMatchingExecutable"/> returns null
    /// when no executable in the list matches the game name.
    /// </summary>
    [Fact]
    public void FindMatchingExecutable_WhenNoMatch_ReturnsNull()
    {
        // Arrange
        var executables = new[]
        {
            @"C:\Games\SomeGame\launcher.exe",
            @"C:\Games\SomeGame\setup.exe"
        };
        var gameName = "Cyberpunk 2077";

        // Act
        var result = GameScannerHelpers.FindMatchingExecutable(executables, gameName);

        // Assert
        Assert.Null(result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FindMatchingExecutable"/> returns null
    /// when the provided executable list is empty.
    /// </summary>
    [Fact]
    public void FindMatchingExecutable_EmptyList_ReturnsNull()
    {
        // Arrange
        var executables = Array.Empty<string>();
        var gameName = "Test Game";

        // Act
        var result = GameScannerHelpers.FindMatchingExecutable(executables, gameName);

        // Assert
        Assert.Null(result);
    }

    #endregion

    #region FilterExecutables Tests

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FilterExecutables"/> removes executables
    /// that match any of the provided exclusion patterns.
    /// </summary>
    [Fact]
    public void FilterExecutables_RemovesExcludedPatterns()
    {
        // Arrange
        var executables = new[]
        {
            @"C:\Games\Test\Game.exe",
            @"C:\Games\Test\unins000.exe",
            @"C:\Games\Test\setup.exe",
            @"C:\Games\Test\CrashReporter.exe",
            @"C:\Games\Test\GameLauncher.exe",
            @"C:\Games\Test\update.exe"
        };
        var excludePatterns = new[] { "unins", "setup", "crash", "launcher", "update" };

        // Act
        var result = GameScannerHelpers.FilterExecutables(executables, excludePatterns);

        // Assert
        Assert.Single(result);
        Assert.Contains(@"C:\Games\Test\Game.exe", result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FilterExecutables"/> performs case-insensitive
    /// pattern matching when filtering executables.
    /// </summary>
    [Fact]
    public void FilterExecutables_CaseInsensitive()
    {
        // Arrange
        var executables = new[]
        {
            @"C:\Games\Test\CRASHREPORTER.EXE",
            @"C:\Games\Test\CrashReporter.exe",
            @"C:\Games\Test\Game.exe"
        };
        var excludePatterns = new[] { "crash" };

        // Act
        var result = GameScannerHelpers.FilterExecutables(executables, excludePatterns);

        // Assert
        Assert.Single(result);
        Assert.Contains(@"C:\Games\Test\Game.exe", result);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FilterExecutables"/> returns all executables
    /// when no exclusion patterns are provided.
    /// </summary>
    [Fact]
    public void FilterExecutables_NoExclusions_ReturnsAll()
    {
        // Arrange
        var executables = new[]
        {
            @"C:\Games\Test\Game.exe",
            @"C:\Games\Test\Launcher.exe"
        };
        var excludePatterns = Array.Empty<string>();

        // Act
        var result = GameScannerHelpers.FilterExecutables(executables, excludePatterns);

        // Assert
        Assert.Equal(2, result.Count);
    }

    /// <summary>
    /// Verifies that <see cref="GameScannerHelpers.FilterExecutables"/> returns an empty list
    /// when all provided executables match at least one exclusion pattern.
    /// </summary>
    [Fact]
    public void FilterExecutables_AllExcluded_ReturnsEmpty()
    {
        // Arrange
        var executables = new[]
        {
            @"C:\Games\Test\setup.exe",
            @"C:\Games\Test\uninstall.exe"
        };
        var excludePatterns = new[] { "setup", "uninstall" };

        // Act
        var result = GameScannerHelpers.FilterExecutables(executables, excludePatterns);

        // Assert
        Assert.Empty(result);
    }

    #endregion
}
