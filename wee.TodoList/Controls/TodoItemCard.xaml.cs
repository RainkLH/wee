using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using wee.TodoList.Models;

namespace wee.TodoList.Controls;

public partial class TodoItemCard : UserControl
{
    public TodoItemCard()
    {
        InitializeComponent();
    }

    private void CompleteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is TodoItem item)
        {
            var detailVm = FindVisualParent<Views.DetailWindow>(this)?.DataContext as ViewModels.DetailViewModel;
            detailVm?.ToggleCompleteCommand.Execute(item);
        }
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && DataContext is TodoItem item && !item.IsCompleted)
        {
            var detailVm = FindVisualParent<Views.DetailWindow>(this)?.DataContext as ViewModels.DetailViewModel;
            detailVm?.EditCommand.Execute(item);
        }
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(child);
        while (parent != null)
        {
            if (parent is T typed) return typed;
            parent = VisualTreeHelper.GetParent(parent);
        }
        return null;
    }
}
