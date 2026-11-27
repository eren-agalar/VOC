using System.Windows.Controls;

namespace VOC.Views;

public partial class FavoritesPage : Page
{
    public FavoritesPage()
    {
        InitializeComponent();
        Library.Init(true);
    }
}
