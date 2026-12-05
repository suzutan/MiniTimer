using System.ComponentModel;
using MiniTimer.Models;

namespace MiniTimer.Localization;

public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    Loc() { }

    public Strings S { get; private set; } = Strings.For(Language.En);

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Set(Language language)
    {
        var s = Strings.For(language);
        if (s == S) return;
        S = s;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(S)));
    }
}
