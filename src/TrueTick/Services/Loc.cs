using System.ComponentModel;
using System.Windows.Data;

namespace TrueTick.Services;

/// <summary>
/// WPF XAML bağlamaları için canlı güncellenen yerelleştirme vekili.
/// Dil değiştiğinde yeniden başlatma gerektirmeden tüm XAML metinlerini anında yeniler.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Current { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Strings.GetByKey(key);

    public void NotifyLanguageChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
