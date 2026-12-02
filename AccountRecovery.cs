using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using WallcretePM.Data;

namespace WallcretePM;

/// <summary>One-time administrator recovery key support.</summary>
public static class RecoveryKeyService
{
    private const string HashSetting = "AdminRecoveryHash";
    private const string UserSetting = "AdminRecoveryUserId";

    public static string GenerateAndStore(long adminUserId)
    {
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction();

        using (var check = connection.CreateCommand())
        {
            check.Transaction = transaction;
            check.CommandText = "SELECT Role, IsActive FROM Users WHERE Id=$id";
            check.Parameters.AddWithValue("$id", adminUserId);
            using var reader = check.ExecuteReader();
            if (!reader.Read() || reader.IsDBNull(0) || reader.GetString(0) != "مدیر" || reader.GetInt32(1) != 1)
                throw new InvalidOperationException("فقط حساب مدیر فعال می‌تواند کلید بازیابی دریافت کند.");
        }

        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var hash = Security.PasswordHash(key);

        SaveSetting(connection, transaction, HashSetting, hash);
        SaveSetting(connection, transaction, UserSetting, adminUserId.ToString());

        using (var audit = connection.CreateCommand())
        {
            audit.Transaction = transaction;
            audit.CommandText = "INSERT INTO AuditLog(UserName,Action,Entity,EntityId,At) SELECT UserName,'ایجاد کلید بازیابی','امنیت حساب',$id,datetime('now') FROM Users WHERE Id=$id";
            audit.Parameters.AddWithValue("$id", adminUserId);
            audit.ExecuteNonQuery();
        }

        transaction.Commit();
        return key;
    }

    public static bool TryResetAdministratorPassword(string recoveryKey, string newPassword, out string message)
    {
        message = "کلید بازیابی معتبر نیست یا برای حساب مدیر فعالی ثبت نشده است.";
        if (string.IsNullOrWhiteSpace(recoveryKey) || string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8)
        {
            message = "کلید بازیابی و رمز جدید معتبر وارد کنید؛ رمز باید حداقل ۸ نویسه باشد.";
            return false;
        }

        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction();

        string? storedHash = ReadSetting(connection, transaction, HashSetting);
        string? userIdText = ReadSetting(connection, transaction, UserSetting);
        if (string.IsNullOrWhiteSpace(storedHash) || !long.TryParse(userIdText, out long userId) ||
            !Security.Verify(recoveryKey.Trim(), storedHash))
        {
            transaction.Rollback();
            return false;
        }

        string userName;
        using (var user = connection.CreateCommand())
        {
            user.Transaction = transaction;
            user.CommandText = "SELECT UserName FROM Users WHERE Id=$id AND Role='مدیر' AND IsActive=1";
            user.Parameters.AddWithValue("$id", userId);
            var value = user.ExecuteScalar();
            if (value is null || value == DBNull.Value)
            {
                transaction.Rollback();
                return false;
            }
            userName = Convert.ToString(value) ?? "";
        }

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = "UPDATE Users SET PasswordHash=$hash WHERE Id=$id AND Role='مدیر' AND IsActive=1";
            update.Parameters.AddWithValue("$hash", Security.PasswordHash(newPassword));
            update.Parameters.AddWithValue("$id", userId);
            if (update.ExecuteNonQuery() != 1)
            {
                transaction.Rollback();
                return false;
            }
        }

        // The recovery key is one-time. The administrator must generate a new one after signing in.
        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM AppSettings WHERE Key IN ($hashKey,$userKey)";
            clear.Parameters.AddWithValue("$hashKey", HashSetting);
            clear.Parameters.AddWithValue("$userKey", UserSetting);
            clear.ExecuteNonQuery();
        }

        using (var audit = connection.CreateCommand())
        {
            audit.Transaction = transaction;
            audit.CommandText = "INSERT INTO AuditLog(UserName,Action,Entity,At) VALUES($u,'بازیابی رمز عبور','امنیت حساب',datetime('now'))";
            audit.Parameters.AddWithValue("$u", userName);
            audit.ExecuteNonQuery();
        }

        transaction.Commit();
        message = "رمز مدیر با موفقیت بازنشانی شد. کلید بازیابی یک‌بارمصرف بود و اکنون باطل شده است.";
        return true;
    }

    private static void SaveSetting(SqliteConnection connection, SqliteTransaction transaction, string key, string value)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO AppSettings(Key,Value) VALUES($key,$value) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    private static string? ReadSetting(SqliteConnection connection, SqliteTransaction transaction, string key)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Value FROM AppSettings WHERE Key=$key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() is object value && value != DBNull.Value ? Convert.ToString(value) : null;
    }
}

public sealed class PasswordRecoveryWindow : Window
{
    private readonly TextBox _recoveryKey = new();
    private readonly PasswordBox _password = new();
    private readonly PasswordBox _confirm = new();

    public PasswordRecoveryWindow()
    {
        Title = "بازیابی رمز مدیر | والکریت PM";
        Width = 470;
        Height = 410;
        MinWidth = 470;
        MinHeight = 410;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("B Nazanin");
        Background = Brushes.White;

        var panel = new StackPanel { Margin = new Thickness(26) };
        panel.Children.Add(new TextBlock { Text = "بازیابی رمز عبور مدیر", FontSize = 23, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(36, 59, 90)), Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new TextBlock { Text = "کلید بازیابی‌ای را که قبلاً در بخش تنظیمات ایجاد و خارج از نرم‌افزار نگهداری کرده‌اید وارد کنید.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.SlateGray, Margin = new Thickness(0, 0, 0, 14) });
        AddField(panel, "کلید بازیابی", _recoveryKey);
        AddField(panel, "رمز عبور جدید (حداقل ۸ نویسه)", _password);
        AddField(panel, "تکرار رمز عبور جدید", _confirm);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 22, 0, 0) };
        var reset = new Button { Content = "بازنشانی رمز", Width = 125, Height = 38, Margin = new Thickness(0, 0, 8, 0), Background = new SolidColorBrush(Color.FromRgb(49, 95, 152)), Foreground = Brushes.White };
        reset.Click += Reset_Click;
        var cancel = new Button { Content = "انصراف", Width = 90, Height = 38 };
        cancel.Click += (_, _) => DialogResult = false;
        buttons.Children.Add(reset);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        Content = panel;
    }

    private static void AddField(Panel panel, string label, Control control)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(2, 9, 2, 4), Foreground = Brushes.SlateGray });
        control.Height = 36;
        control.Margin = new Thickness(0, 0, 0, 2);
        if (control is TextBox text) text.Padding = new Thickness(8, 5, 8, 5);
        if (control is PasswordBox password) password.Padding = new Thickness(8, 5, 8, 5);
        panel.Children.Add(control);
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (_password.Password != _confirm.Password)
        {
            MessageBox.Show("رمز عبور و تکرار آن یکسان نیستند.", "بازیابی رمز", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            if (!RecoveryKeyService.TryResetAdministratorPassword(_recoveryKey.Text, _password.Password, out var message))
            {
                MessageBox.Show(message, "بازیابی رمز", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MessageBox.Show(message, "بازیابی رمز", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("بازیابی رمز انجام نشد: " + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
