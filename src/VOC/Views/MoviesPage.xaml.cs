using System.Windows.Controls;
using VOC.Core.Models;
using VOC.ViewModels;

namespace VOC.Views;

public partial class MoviesPage : Page
{
    public MoviesPage(MoviesViewModel vm)
    {
        InitializeComponent();
        Browser.Init(vm, "Filmler", "Film ara…");
    }

    public void Select(MediaItem item) => Browser.Select(item);
}
