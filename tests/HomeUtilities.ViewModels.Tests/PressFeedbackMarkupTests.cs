using System.Xml.Linq;

namespace HomeUtilities.ViewModels.Tests;

/// <summary>T-067: whatever can be tapped as a whole shows that it was pressed.</summary>
public sealed class PressFeedbackMarkupTests
{
    [Fact]
    public void Every_element_with_a_tap_gesture_has_the_press_effect()
    {
        var views = Path.Combine(RepositoryRoot(), "src", "HomeUtilities.App", "Views");
        var missing = new List<string>();
        var found = 0;
        foreach (var file in Directory.EnumerateFiles(views, "*.xaml"))
        {
            foreach (var recognizer in XDocument.Load(file).Descendants().Where(e => e.Name.LocalName == "TapGestureRecognizer"))
            {
                found++;
                var owner = recognizer.Parent!.Parent!;
                if (!owner.Attributes().Any(a => a.Name.LocalName == "PressFeedback.Enabled" && a.Value == "True"))
                {
                    missing.Add($"{Path.GetFileName(file)}: {owner.Name.LocalName}");
                }
            }
        }

        foreach (var file in Directory.EnumerateFiles(views, "*.cs"))
        {
            var code = File.ReadAllText(file);
            var recognizers = code.Split("new TapGestureRecognizer").Length - 1;
            found += recognizers;
            if (recognizers > code.Split("PressFeedback.SetEnabled(").Length - 1)
            {
                missing.Add(Path.GetFileName(file));
            }
        }

        Assert.True(found > 50, $"Only {found} tap gestures were found: the search is broken.");
        Assert.Empty(missing);
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "HomeUtilities.Tests.slnf")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
