namespace HomeUtilities.ViewModels.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hu-settings-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "preferences.json");

    [Fact]
    public void Values_SurviveReopening()
    {
        var store = new JsonSettingsStore(FilePath);
        store.SetString("theme", "Dark");
        store.SetString("language", "ru");

        var reopened = new JsonSettingsStore(FilePath);

        Assert.Equal("Dark", reopened.GetString("theme"));
        Assert.Equal("ru", reopened.GetString("language"));
    }

    [Fact]
    public void Null_RemovesTheValue()
    {
        var store = new JsonSettingsStore(FilePath);
        store.SetString("theme", "Dark");

        store.SetString("theme", null);

        Assert.Null(store.GetString("theme"));
        Assert.Null(new JsonSettingsStore(FilePath).GetString("theme"));
    }

    [Fact]
    public void MissingFile_MeansNoValues() => Assert.Null(new JsonSettingsStore(FilePath).GetString("theme"));

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("{\"theme\":5}")]
    public void DamagedFile_MeansDefaults_AndCanBeWrittenAgain(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, content);

        var store = new JsonSettingsStore(FilePath);

        Assert.Null(store.GetString("theme"));
        store.SetString("theme", "Light");
        Assert.Equal("Light", new JsonSettingsStore(FilePath).GetString("theme"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
