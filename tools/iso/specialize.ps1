# Runs inside Windows Setup (specialize), before any user exists.
$log = "$env:WINDIR\Setup\OpTicX\specialize.log"
"start $(Get-Date -Format s)" | Set-Content $log
# Lets the first-run screens go on without internet.
reg.exe add HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OOBE /v BypassNRO /t REG_DWORD /d 1 /f | Out-Null

# Privacy page: not shown, and everything it asks is off. Settings > Privacy turns any of it back on.
reg.exe add HKLM\SOFTWARE\Policies\Microsoft\Windows\OOBE /v DisablePrivacyExperience /t REG_DWORD /d 1 /f | Out-Null
reg.exe add HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location /v Value /t REG_SZ /d Deny /f | Out-Null
reg.exe add HKLM\SOFTWARE\Microsoft\Settings\FindMyDevice /v LocationSyncEnabled /t REG_DWORD /d 0 /f | Out-Null
reg.exe add HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection /v AllowTelemetry /t REG_DWORD /d 1 /f | Out-Null
reg.exe add HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection /v MaxTelemetryAllowed /t REG_DWORD /d 1 /f | Out-Null
# The same for every new user, plus the dark theme from the first second.
reg.exe load HKU\OpTicXDefault "$env:SystemDrive\Users\Default\NTUSER.DAT" | Out-Null
if ($LASTEXITCODE -eq 0) {
    $u = 'HKU\OpTicXDefault\Software\Microsoft'
    foreach ($v in @("$u\Windows\CurrentVersion\AdvertisingInfo", 'Enabled'),
                   @("$u\Windows\CurrentVersion\Privacy", 'TailoredExperiencesWithDiagnosticDataEnabled'),
                   @("$u\Input\TIPC", 'Enabled'), @("$u\Personalization\Settings", 'AcceptedPrivacyPolicy'),
                   @("$u\Speech_OneCore\Settings\OnlineSpeechPrivacy", 'HasAccepted'),
                   @("$u\Windows\CurrentVersion\Themes\Personalize", 'AppsUseLightTheme'),
                   @("$u\Windows\CurrentVersion\Themes\Personalize", 'SystemUsesLightTheme')) {
        reg.exe add $v[0] /v $v[1] /t REG_DWORD /d 0 /f | Out-Null
    }
    reg.exe unload HKU\OpTicXDefault | Out-Null
}

# These apps are never installed for anyone.
# From catalog/apps: the removable apps, minus Outlook and Phone Link (in no profile). The Store can install them again.
$apps = 'Clipchamp.Clipchamp', 'Microsoft.Copilot', 'Microsoft.Windows.DevHome', 'MicrosoftCorporationII.MicrosoftFamily',
        'Microsoft.WindowsFeedbackHub', '7EE7776C.LinkedInforWindows', 'Microsoft.WindowsMaps', 'Microsoft.BingNews',
        'Microsoft.PowerAutomateDesktop', 'Microsoft.MicrosoftSolitaireCollection', 'MSTeams', 'Microsoft.Getstarted',
        'Microsoft.Todos', 'Microsoft.BingWeather'
try {
    foreach ($p in Get-AppxProvisionedPackage -Online | Where-Object { $apps -contains $_.DisplayName }) {
        try { Remove-AppxProvisionedPackage -Online -AllUsers -PackageName $p.PackageName -ErrorAction Stop | Out-Null; "ok $($p.DisplayName)" | Add-Content $log }
        catch { "failed $($p.DisplayName): $($_.Exception.Message)" | Add-Content $log }
    }
}
catch { "failed: $($_.Exception.Message)" | Add-Content $log }
exit 0   # never stops Setup
