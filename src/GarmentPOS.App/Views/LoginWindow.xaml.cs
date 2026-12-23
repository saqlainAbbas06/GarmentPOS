using System.Windows;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Views;

public partial class LoginWindow : Window
{
    public User? LoggedInUser { get; private set; }

    public LoginWindow()
    {
        InitializeComponent();
        ShopName.Text = Session.ShopName;
        Loaded += (_, _) => UserBox.Focus();
    }

    // The password is typed either in the PasswordBox (hidden) or the TextBox (visible)
    private string Password => ShowPass.IsChecked == true ? PassText.Text : PassBox.Password;

    private void ShowPass_Changed(object sender, RoutedEventArgs e)
    {
        var show = ShowPass.IsChecked == true;
        if (show) PassText.Text = PassBox.Password; else PassBox.Password = PassText.Text;
        PassText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        PassBox.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SignIn_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        ErrorText.Text = "";
        var username = UserBox.Text.Trim();
        if (username.Length == 0 || Password.Length == 0)
        {
            ErrorText.Text = "Enter username and password.";
            return;
        }

        var user = UserRepository.Authenticate(username, Password);
        if (user is null)
        {
            AuditLog.Write(null, "Login Failed", username);
            ErrorText.Text = "Invalid username or password.";
            PassBox.Clear();
            PassText.Clear();
            return;
        }

        AuditLog.Write(user.UserId, "Login", user.Username);
        LoggedInUser = user;
        DialogResult = true;   // closes the window
    });
}
