using System.Windows;
using System.Windows.Input;
using WallcretePM.Data;
using Microsoft.Data.Sqlite;

namespace WallcretePM;

public partial class LoginWindow : Window
{
    public AuthenticatedUser? User { get; private set; }

    public LoginWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => PasswordBox.Focus();
    }

    private void Login_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Login_Click(sender, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        var name = UserNameBox.Text.Trim();
        var password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(password))
        {
            ErrorText.Text = "نام کاربری و رمز عبور را وارد کنید.";
            return;
        }

        try
        {
            using var c = Database.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT Id,FullName,UserName,PasswordHash,Role FROM Users WHERE UserName=$u AND IsActive=1";
            cmd.Parameters.AddWithValue("$u", name);

            using var r = cmd.ExecuteReader();
            if (!r.Read() || !Security.Verify(password, r.IsDBNull(3) ? "" : r.GetString(3)))
            {
                ErrorText.Text = "نام کاربری یا رمز عبور صحیح نیست، یا حساب غیرفعال است.";
                PasswordBox.Clear();
                PasswordBox.Focus();
                return;
            }

            User = new AuthenticatedUser(
                r.GetInt64(0),
                r.GetString(1),
                r.GetString(2),
                r.IsDBNull(4) ? "مشاهده‌گر" : r.GetString(4));

            r.Close();

            using var log = c.CreateCommand();
            log.CommandText = "INSERT INTO AuditLog(UserName,Action,Entity,At) VALUES($u,'ورود','کاربر',datetime('now'))";
            log.Parameters.AddWithValue("$u", name);
            log.ExecuteNonQuery();

            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "خطا در ورود: " + ex.Message;
        }
    }
}

public sealed record AuthenticatedUser(long Id, string FullName, string UserName, string Role);
