using System.Windows.Controls;
using VOC.Core.Models;
using VOC.ViewModels;

namespace VOC.Views;

public partial class SeriesPage : Page
{
    public SeriesPage(SeriesViewModel vm)
    {
        InitializeComponent();
        Browser.Init(vm, "Diziler", "Dizi ara…");
    }

    public void Select(MediaItem item) => Browser.Select(item);
}
