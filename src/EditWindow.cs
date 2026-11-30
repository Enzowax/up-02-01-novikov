using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.SqlClient;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace TradePractice;

internal abstract class EditWindow : Window
{
    protected StackPanel Fields { get; } = new();

    protected EditWindow(Window owner, string title)
    {
        Owner = owner;
        Ui.ConfigureWindow(this, title);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = 710;
        Height = Math.Min(795, SystemParameters.WorkArea.Height - 30);
        MinWidth = 530;
        MinHeight = 500;
        ShowInTaskbar = false;
        var root = new DockPanel { Margin = new Thickness(22, 14, 22, 15) };
        var titleText = Ui.Text(title, 23, true);
        titleText.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(titleText, Dock.Top);
        root.Children.Add(titleText);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0) };
        var save = Ui.Button("Сохранить", () => Run(() =>
        {
            Save();
            DialogResult = true;
        }), true);
        save.IsDefault = true;
        footer.Children.Add(save);
        var back = Ui.Button("Назад", Close);
        back.IsCancel = true;
        footer.Children.Add(back);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(new ScrollViewer { Content = Fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var canvas = new Grid { Background = Ui.Theme("Canvas") };
        canvas.Children.Add(root);
        Content = canvas;
    }

    protected abstract void Save();

    protected void Run(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or SqlException or EntityException or
            DbUpdateException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            var message = ex is SqlException or EntityException or DbUpdateException ?
                "Не удалось сохранить запись. Проверьте подключение и обновите данные перед повтором." : ex.Message;
#if PRACTICE_TEST
            PracticeTest.Message(ex.ToString());
#else
            MessageBox.Show(this, message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
#endif
        }
    }

    protected void AddField(string name, Control control)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 8, 6) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(166) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(Ui.Text(name, 14, true));
        Grid.SetColumn(control, 1);
        Ui.Label(control, name);
        row.Children.Add(control);
        Fields.Children.Add(row);
    }

    protected TextBox Input(string name, string? value = null, int length = 80, bool readOnly = false)
    {
        var input = new TextBox { Text = value ?? "", MaxLength = length, IsReadOnly = readOnly };
        AddField(name, input);
        return input;
    }

    protected ComboBox Pick(string name, IEnumerable<Lookup> values, int? selected, bool addToForm = true)
    {
        var control = new ComboBox { ItemsSource = values, DisplayMemberPath = nameof(Lookup.Name),
            SelectedValuePath = nameof(Lookup.Id), SelectedValue = selected };
        if (addToForm) AddField(name, control);
        else Ui.Label(control, name);
        return control;
    }

    protected static int Selected(ComboBox combo, string field) => combo.SelectedValue is int id ? id :
        throw new InvalidOperationException($"Выберите значение в поле «{field}».");

    protected static string Required(TextBox input, string field) => string.IsNullOrWhiteSpace(input.Text) ?
        throw new InvalidOperationException($"Заполните поле «{field}».") : input.Text.Trim();
}
