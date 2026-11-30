using System.Globalization;
using System.Data.Entity.Core;
using System.Data.SqlClient;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace TradePractice;

internal sealed class ProductEditor : EditWindow
{
    private readonly Store store;
    private readonly Session session;
    private readonly Product? original;
    private readonly TextBox article;
    private readonly TextBox name;
    private readonly ComboBox category;
    private readonly TextBox description;
    private readonly ComboBox manufacturer;
    private readonly ComboBox supplier;
    private readonly TextBox price;
    private readonly ComboBox unit;
    private readonly TextBox stock;
    private readonly TextBox discount;
    private BitmapSource? selectedPhoto;

    public ProductEditor(Window owner, Store store, Session session, Product? product)
        : base(owner, product is null ? "Добавление товара" : "Редактирование товара")
    {
        this.store = store;
        this.session = session;
        original = product;
        if (product is not null) Input("ID товара", product.Id.ToString(), readOnly: true);
        article = Input("Артикул", product?.Article, 32);
        name = Input("Наименование", product?.Name, 260);
        category = Pick("Категория", store.Categories(), product?.CategoryId);
        description = Input("Описание", product?.Description, 2000);
        description.AcceptsReturn = true;
        description.TextWrapping = TextWrapping.Wrap;
        description.Height = 60;
        description.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        manufacturer = Pick("Производитель", store.Manufacturers(), product?.ManufacturerId);
        supplier = Pick("Поставщик", store.Suppliers(), product?.SupplierId);
        price = Input("Цена, ₽", product?.Price.ToString("0.00"), 15);
        unit = Pick("Единица измерения", store.Units(), product?.UnitId);
        stock = Input("Количество на складе", (product?.Stock ?? 0).ToString(), 10);
        discount = Input("Скидка, %", (product?.Discount ?? 0).ToString("0.##"), 6);
        var image = new Image { Source = Ui.Photo(product?.Photo), Width = 140, Height = 93, Stretch = Stretch.Uniform,
            Margin = new Thickness(0, 0, 12, 0) };
        var photoRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        photoRow.Children.Add(image);
        photoRow.Children.Add(Ui.Button("Выбрать фото", () => Run(() =>
        {
#if PRACTICE_TEST
            if (PracticeTest.PhotoPath is string photoPath)
            {
                selectedPhoto = Ui.ReadImage(photoPath, resize: true);
                image.Source = selectedPhoto;
                return;
            }
#endif
            var dialog = new OpenFileDialog { Title = "Выбор фотографии товара",
                Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp|Все файлы|*.*" };
            if (dialog.ShowDialog(this) != true) return;
            selectedPhoto = Ui.ReadImage(dialog.FileName, resize: true);
            image.Source = selectedPhoto;
        })));
        Fields.Children.Add(photoRow);
    }

    protected override void Save()
    {
        string articleValue = Required(article, "Артикул");
        string nameValue = Required(name, "Наименование");
        int categoryId = Selected(category, "Категория");
        int makerId = Selected(manufacturer, "Производитель");
        int supplierId = Selected(supplier, "Поставщик");
        int unitId = Selected(unit, "Единица измерения");
        decimal priceValue = ReadAmount(price, "Цена", 9999999999.99m);
        decimal discountValue = ReadAmount(discount, "Скидка", 100);
        if (!int.TryParse(stock.Text, NumberStyles.None, CultureInfo.CurrentCulture, out int stockValue))
            throw new InvalidOperationException("Введите целое неотрицательное количество товара.");

        string? photo = original?.Photo;
        string? newPath = null;
        if (selectedPhoto is not null)
        {
            Directory.CreateDirectory(Path.Combine(Ui.ImageRoot, "custom"));
            photo = $"custom/{Guid.NewGuid():N}.png";
            newPath = Path.Combine(Ui.ImageRoot, photo);
        }
        try
        {
            if (newPath is not null)
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(selectedPhoto!));
                using var file = File.Create(newPath);
                encoder.Save(file);
            }
            store.SaveProduct(session, original?.Id, new ProductDraft(articleValue, nameValue, categoryId,
                description.Text.Trim(), makerId, supplierId, priceValue, unitId, stockValue, discountValue, photo));
        }
        catch
        {
            if (newPath is not null) TryRemove(newPath);
            throw;
        }
        if (newPath is not null) RemoveUnusedPhoto(store, original?.Photo);
    }

    private static decimal ReadAmount(TextBox input, string field, decimal maximum)
    {
        const NumberStyles style = NumberStyles.AllowDecimalPoint;
        string text = input.Text.Trim().Replace('.', ',');
        if (!decimal.TryParse(text, style, CultureInfo.CurrentCulture, out decimal amount) ||
            amount < 0 || amount > maximum || amount != decimal.Round(amount, 2))
            throw new InvalidOperationException($"Поле «{field}» должно содержать число от 0 до {maximum} с точностью до сотых.");
        return amount;
    }

    /// <summary>Удаляет прежний файл после успешной записи, если на него больше нет ссылок в каталоге.</summary>
    public static void RemoveUnusedPhoto(Store store, string? photo)
    {
        if (string.IsNullOrEmpty(photo)) return;
        try
        {
            if (!store.IsPhotoUsed(photo)) TryRemove(Path.Combine(Ui.ImageRoot, photo));
        }
        catch (Exception ex) when (ex is EntityException or SqlException)
        {
            // При недоступной БД нельзя подтвердить отсутствие других ссылок.
        }
    }

    private static void TryRemove(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Запись в БД уже сохранена. Недоступный файл остаётся для ручной очистки.
        }
    }
}
