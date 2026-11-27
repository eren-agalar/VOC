using System.Windows.Controls;

namespace VOC.Views;

public partial class RecentsPage : Page
{
    public RecentsPage()
    {
        InitializeComponent();
        Library.Init(false);
    }
}
