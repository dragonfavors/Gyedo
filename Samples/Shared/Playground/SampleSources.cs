using System.Reflection;

namespace Gyedo.Samples.Playground;

/// <summary>공통 C#과 현재 플랫폼의 화면 파일을 앱에 포함된 소스에서만 읽습니다.</summary>
public sealed class SampleSources
{
    private readonly Dictionary<string, (Assembly Assembly, string Name)> resources = new();
    private readonly string extension;

    public SampleSources(Assembly views)
    {
        foreach (var assembly in new[] { typeof(SampleSources).Assembly, views }.Distinct())
        {
            foreach (string name in assembly.GetManifestResourceNames())
            {
                string path = name.Replace('\\', '/');
                if (!path.StartsWith("Source/", StringComparison.Ordinal)) continue;
                this.resources.Add(path["Source/".Length..], (assembly, name));
            }
        }
        this.extension = this.resources.ContainsKey("App.axaml") ? ".axaml" : ".xaml";
    }

    public SourceViewModel ForLesson(ILesson lesson)
    {
        string type = lesson.GetType().Name;
        string view = "Features/Playground/";
        var files = new List<string>
        {
            $"Playground/Lessons/{type}.cs",
            view + "Lessons/" + type.Replace("ViewModel", "View") + this.extension
        };
        if (lesson is JourneyViewModel) files.Add(view + "Lessons/PlaceView" + this.extension);
        if (lesson is DialogsViewModel) files.Add(view + "Lessons/MemoView" + this.extension);
        files.AddRange(["Playground/ShellViewModel.cs", view + "ShellView" + this.extension,
            "Gallery/SampleServices.cs", "GalleryBootstrapper.cs", "App" + this.extension, "Playground/Journal.cs"]);
        if (this.resources.ContainsKey("App" + this.extension + ".cs")) files.Add("App" + this.extension + ".cs");
        return this.Create(lesson.DisplayName, files);
    }

    public SourceViewModel ForExample(string folder, string title)
    {
        var files = this.resources.Keys
            .Where(path => path.StartsWith(folder + "/", StringComparison.Ordinal)
                || path.StartsWith("Features/" + folder + "/", StringComparison.Ordinal))
            .OrderByDescending(path => path.EndsWith("/ShellViewModel.cs", StringComparison.Ordinal))
            .ThenBy(path => path.StartsWith("Features/", StringComparison.Ordinal))
            .ThenBy(path => path, StringComparer.Ordinal)
            .ToList();
        files.Add("Gallery/SampleServices.cs");
        if (folder == "CustomStartup") files.Add("App" + this.extension + ".cs");
        return this.Create(title, files);
    }

    private SourceViewModel Create(string title, List<string> paths)
    {
        var files = paths.ToDictionary(Path.GetFileName, path => this.resources[path]);
        return new SourceViewModel(title, files.Keys, file =>
        {
            var (assembly, name) = files[file];
            using var stream = assembly.GetManifestResourceStream(name);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });
    }
}
