using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>Admin only: who can log in and with which role.</summary>
public partial class UsersPage : UserControl, IPage
{
    public UsersPage() => InitializeComponent();

    public void RefreshData() => UsersGrid.ItemsSource = UserRepository.GetAll();

    private User? Selected => UsersGrid.SelectedItem as User;

    private void Add_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (EditDialogs.EditUser(null)) RefreshData();
    });

    private void Edit_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (Selected is not { } u) { Ui.Error("Select a user."); return; }
        if (EditDialogs.EditUser(u)) RefreshData();
    });

    private void ResetPassword_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (Selected is not { } u) { Ui.Error("Select a user."); return; }
        EditDialogs.ChangePassword(u, requireCurrent: false);
    });
}
