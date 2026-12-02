$ErrorActionPreference = "Stop"
$path = Join-Path $PSScriptRoot "MainWindow.xaml"

if (-not (Test-Path $path)) {
    throw "فایل MainWindow.xaml در همین پوشه پیدا نشد. این اسکریپت را در ریشه پروژه اجرا کنید."
}

$content = Get-Content -LiteralPath $path -Raw -Encoding UTF8
if ($content.Contains('Value="Segoe UI"')) {
    $content = $content.Replace('Value="Segoe UI"', 'Value="B Nazanin"')
    Set-Content -LiteralPath $path -Value $content -Encoding UTF8
    Write-Host "فونت دکمه‌های پنجره اصلی به B Nazanin تغییر کرد."
}
elseif ($content.Contains('Value="B Nazanin"')) {
    Write-Host "فونت قبلاً اصلاح شده است؛ تغییری لازم نبود."
}
else {
    throw 'عبارت فونت مورد انتظار پیدا نشد؛ فایل را دستی بررسی کنید.'
}
