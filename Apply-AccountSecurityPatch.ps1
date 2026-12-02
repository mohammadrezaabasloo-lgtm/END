$ErrorActionPreference = 'Stop'
$root = (Get-Location).Path
$required = @('LoginWindow.xaml','LoginWindow.xaml.cs','MainWindow.xaml','MainWindow.xaml.cs','UserDialog.cs','WallcretePM.csproj')
foreach ($file in $required) {
    if (-not (Test-Path (Join-Path $root $file))) { throw "فایل $file در پوشه جاری پیدا نشد. اسکریپت را در ریشه پروژه اجرا کنید." }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $root "AccountSecurity-Backup-$stamp"
New-Item -ItemType Directory -Path $backup | Out-Null
foreach ($file in $required) { Copy-Item (Join-Path $root $file) $backup }

function Replace-Once([string]$Path, [string]$Old, [string]$New, [string]$Description) {
    $full = Join-Path $root $Path
    $content = [System.IO.File]::ReadAllText($full)
    $count = ([regex]::Matches($content, [regex]::Escape($Old))).Count
    if ($count -ne 1) { throw "الگوی موردنیاز برای '$Description' در $Path دقیقاً یک‌بار پیدا نشد (تعداد: $count). فایل‌ها از نسخه پشتیبان قابل بازیابی هستند." }
    $content = $content.Replace($Old, $New)
    [System.IO.File]::WriteAllText($full, $content, [System.Text.UTF8Encoding]::new($false))
}

# Login screen: remove misleading default username and add recovery action.
Replace-Once 'LoginWindow.xaml' 'Text="admin" KeyDown="Login_KeyDown"' 'KeyDown="Login_KeyDown"' 'حذف نام کاربری پیش‌فرض'
$loginXamlOld = @'
      <Button Content="ورود به سامانه" Margin="0,26,0,0"
              IsDefault="True" Click="Login_Click"/>
'@
$loginXamlNew = @'
      <Button Content="ورود به سامانه" Margin="0,26,0,0"
              IsDefault="True" Click="Login_Click"/>
      <Button Content="بازیابی رمز مدیر" Margin="0,8,0,0" Height="38"
              Background="#EAF1FB" Foreground="#315F98" Click="RecoverPassword_Click"/>
'@
Replace-Once 'LoginWindow.xaml' $loginXamlOld $loginXamlNew 'افزودن دکمه بازیابی رمز'

$loginCsOld = @'
}

public sealed record AuthenticatedUser(long Id, string FullName, string UserName, string Role);
'@
$loginCsNew = @'
    private void RecoverPassword_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PasswordRecoveryWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            ErrorText.Text = "رمز مدیر بازنشانی شد؛ اکنون با نام کاربری و رمز جدید وارد شوید.";
            PasswordBox.Clear();
        }
    }
}

public sealed record AuthenticatedUser(long Id, string FullName, string UserName, string Role);
'@
Replace-Once 'LoginWindow.xaml.cs' $loginCsOld $loginCsNew 'افزودن رویداد بازیابی رمز'

# Username is immutable in edit mode; SQL update also deliberately excludes UserName.
Replace-Once 'UserDialog.cs' 'if(id.HasValue) LoadUser(id.Value);' 'if(id.HasValue){LoadUser(id.Value);user.IsReadOnly=true;user.ToolTip="برای جلوگیری از تغییر ناخواسته، نام کاربری حساب موجود قفل است.";}' 'قفل نام کاربری در فرم ویرایش'

$mainCsOld = @'
    private void BackupDatabase_Click(object sender, RoutedEventArgs e)
'@
$mainCsNew = @'
    private void SetupRecoveryKey_Click(object sender, RoutedEventArgs e)
    {
        if (!IsManager) { MessageBox.Show("فقط مدیر سامانه مجاز به ایجاد کلید بازیابی است."); return; }
        var confirm = MessageBox.Show("با ایجاد کلید جدید، کلید بازیابی قبلی باطل می‌شود. کلید جدید فقط یک‌بار نمایش داده می‌شود و باید آن را خارج از رایانه نگهداری کنید. ادامه می‌دهید؟", "ایجاد کلید بازیابی مدیر", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;
        try
        {
            var key = RecoveryKeyService.GenerateAndStore(_currentUser.Id);
            MessageBox.Show("کلید بازیابی مدیر (فقط همین‌بار نمایش داده می‌شود):\n\n" + key + "\n\nآن را در محل امن و جدا از رایانه نگهداری کنید. پس از استفاده برای بازیابی رمز، کلید باطل می‌شود و باید کلید تازه‌ای بسازید.", "کلید بازیابی والکریت PM", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("ایجاد کلید بازیابی انجام نشد: " + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void BackupDatabase_Click(object sender, RoutedEventArgs e)
'@
Replace-Once 'MainWindow.xaml.cs' $mainCsOld $mainCsNew 'افزودن سازوکار ایجاد کلید بازیابی'

$mainXamlOld = @'
         <Button x:Name="BackupButton" Content="تهیه نسخه پشتیبان" HorizontalAlignment="Right" Background="#EAF1FB" Click="BackupDatabase_Click"/>
'@
$mainXamlNew = @'
         <Button x:Name="BackupButton" Content="تهیه نسخه پشتیبان" HorizontalAlignment="Right" Background="#EAF1FB" Click="BackupDatabase_Click"/>
         <Button Content="ایجاد / تعویض کلید بازیابی مدیر" HorizontalAlignment="Right" Margin="3,8,3,3" Click="SetupRecoveryKey_Click"/>
         <TextBlock Text="کلید بازیابی فقط یک‌بار نمایش داده می‌شود؛ آن را خارج از رایانه نگهداری کنید." TextWrapping="Wrap" Foreground="#8A5A24" Margin="4,4,4,0"/>
'@
Replace-Once 'MainWindow.xaml' $mainXamlOld $mainXamlNew 'افزودن دکمه ایجاد کلید بازیابی'

$mainCs = Join-Path $root 'MainWindow.xaml.cs'
$content = [System.IO.File]::ReadAllText($mainCs)
$oldUpdate = '"UPDATE Users SET FullName=$n,UserName=$u,Mobile=$m,Role=$r,IsActive=$a WHERE Id=$id":"UPDATE Users SET FullName=$n,UserName=$u,PasswordHash=$p,Mobile=$m,Role=$r,IsActive=$a WHERE Id=$id"'
$newUpdate = '"UPDATE Users SET FullName=$n,Mobile=$m,Role=$r,IsActive=$a WHERE Id=$id":"UPDATE Users SET FullName=$n,PasswordHash=$p,Mobile=$m,Role=$r,IsActive=$a WHERE Id=$id"'
$count = ([regex]::Matches($content, [regex]::Escape($oldUpdate))).Count
if ($count -ne 1) { throw "الگوی UPDATE کاربران در MainWindow.xaml.cs دقیقاً یک‌بار پیدا نشد (تعداد: $count)." }
$content = $content.Replace($oldUpdate, $newUpdate)
$oldParam = 'cmd.Parameters.AddWithValue("$n",dlg.FullName);cmd.Parameters.AddWithValue("$u",dlg.UserName);cmd.Parameters.AddWithValue("$m",dlg.Mobile);'
$newParam = 'cmd.Parameters.AddWithValue("$n",dlg.FullName);if(id is null)cmd.Parameters.AddWithValue("$u",dlg.UserName);cmd.Parameters.AddWithValue("$m",dlg.Mobile);'
$count = ([regex]::Matches($content, [regex]::Escape($oldParam))).Count
if ($count -ne 1) { throw "الگوی پارامتر نام کاربری در MainWindow.xaml.cs دقیقاً یک‌بار پیدا نشد (تعداد: $count)." }
$content = $content.Replace($oldParam, $newParam)
[System.IO.File]::WriteAllText($mainCs, $content, [System.Text.UTF8Encoding]::new($false))

# Update visible version label to the security patch version.
Replace-Once 'MainWindow.xaml' 'نسخه 2.2.0' 'نسخه 2.2.2' 'به‌روزرسانی شماره نسخه'

Copy-Item (Join-Path $PSScriptRoot 'AccountRecovery.cs') (Join-Path $root 'AccountRecovery.cs') -Force
Write-Host ''
Write-Host 'پچ امنیت حساب والکریت PM اعمال شد.' -ForegroundColor Green
Write-Host "نسخه پشتیبان فایل‌های اولیه: $backup"
Write-Host 'اکنون پروژه را با dotnet build یا GitHub Actions بسازید.'
Write-Host 'پس از ورود به برنامه، از تنظیمات، کلید بازیابی مدیر را ایجاد و خارج از رایانه نگهداری کنید.'
