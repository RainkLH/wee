using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace wee.Ocr.Infrastructure;

// 手写 INotifyPropertyChanged 基类：只有一个窗口一个 ViewModel，不引第三方 MVVM 框架
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}