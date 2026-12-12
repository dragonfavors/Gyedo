using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace Gyedo.Samples.Playground;

public sealed record Entry(string Method, string Detail, string Time);

public partial class Journal
{
    public ObservableCollection<Entry> Entries { get; } = new();

    public void Write(string method, string detail)
    {
        this.Entries.Insert(0, new Entry(method, detail, DateTime.Now.ToString("HH:mm:ss")));
        if (this.Entries.Count > 100) this.Entries.RemoveAt(100);
    }

    [RelayCommand]
    private void Clear() => this.Entries.Clear();
}
