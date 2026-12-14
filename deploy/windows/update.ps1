<#
.SYNOPSIS
ChefBot's updater for the Windows installer: installs the latest release of ChefBot when ChefBot asks for it.

.DESCRIPTION
ChefBot.msi installs this script next to ChefBot.exe and registers it (-Register) as the scheduled task
\ChefBot\Update, which runs as SYSTEM whenever the ChefBot service writes event 9100 to the Application log
(Settings -> About -> Update). The ChefBot service runs as a low-privileged account and can't install anything itself.

The event carries no data, and nothing here trusts what the service writes: the script asks GitHub for the latest
release of FreeReins/chef-bot itself, downloads its installer into a folder only SYSTEM and administrators can change,
checks the file's SHA-256 against the digest GitHub's API gives, and runs it with msiexec. At worst, then, anything
that can write that event can make Windows install the genuine latest release of ChefBot.

It writes how the last update went to last-update.json in "ProgramData\ChefBot Updater", which the ChefBot service may
read and shows in Settings -> About; msiexec's log is update.log next to it.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File update.ps1             # update now (as an administrator)
powershell -NoProfile -ExecutionPolicy Bypass -File update.ps1 -Register   # the installer: register the task
powershell -NoProfile -ExecutionPolicy Bypass -File update.ps1 -Unregister # the installer: remove the task
#>
[CmdletBinding(DefaultParameterSetName = 'Update')]
param(
    [Parameter(ParameterSetName = 'Register')] [switch] $Register,
    [Parameter(ParameterSetName = 'Unregister')] [switch] $Unregister
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue' # Invoke-WebRequest's progress bar makes downloads many times slower

# Keep in step with ChefBot.ResourceAccess (ReleaseAccess.Repository, WindowsUpdaterAccess.RequestEventId).
$Repository = 'FreeReins/chef-bot'
$RequestEventId = 9100
$TaskPath = '\ChefBot\'
$TaskName = 'Update'
# Changed whenever the task's definition below changes, so the installer replaces it; otherwise it is left alone, since
# the installer runs while this task is running it.
$TaskVersion = 'ChefBot updater, version 1'

$StateFolder = Join-Path $env:ProgramData 'ChefBot Updater'
$StatusFile = Join-Path $StateFolder 'last-update.json'
$LogFile = Join-Path $StateFolder 'update.log'
$DownloadFolder = Join-Path $StateFolder 'download'

function Register-UpdateTask {
    $existing = Get-ScheduledTask -TaskPath $TaskPath -TaskName $TaskName -ErrorAction SilentlyContinue
    if ($existing -and $existing.Description -eq $TaskVersion) {
        return
    }

    $query = "&lt;QueryList&gt;&lt;Query Id=`"0`" Path=`"Application`"&gt;&lt;Select Path=`"Application`"&gt;*[System[Provider[@Name='ChefBot'] and EventID=$RequestEventId]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;"
    $xml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>$TaskVersion</Description>
    <URI>$TaskPath$TaskName</URI>
  </RegistrationInfo>
  <Triggers>
    <EventTrigger>
      <Enabled>true</Enabled>
      <Subscription>$query</Subscription>
    </EventTrigger>
  </Triggers>
  <Principals>
    <Principal id="System">
      <UserId>S-1-5-18</UserId>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <ExecutionTimeLimit>PT1H</ExecutionTimeLimit>
    <Enabled>true</Enabled>
  </Settings>
  <Actions Context="System">
    <Exec>
      <Command>%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe</Command>
      <Arguments>-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PSCommandPath"</Arguments>
    </Exec>
  </Actions>
</Task>
"@
    Register-ScheduledTask -Xml $xml -TaskPath $TaskPath -TaskName $TaskName -Force | Out-Null
}

function Unregister-UpdateTask {
    Unregister-ScheduledTask -TaskPath $TaskPath -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
}

function Write-Status([string] $State, [string] $Version, [string] $Message) {
    [ordered]@{
        state   = $State
        version = $Version
        message = $Message
        at      = (Get-Date).ToUniversalTime().ToString('o')
    } | ConvertTo-Json | Set-Content -LiteralPath $StatusFile -Encoding UTF8
}

function Read-Version([string] $Text) {
    $plain = ($Text -split '\+')[0].TrimStart('v')
    if ($plain -notmatch '^(\d+)\.(\d+)\.(\d+)(-.+)?$') {
        return $null
    }
    return [pscustomobject]@{ Number = [version]"$($Matches[1]).$($Matches[2]).$($Matches[3])"; Label = $Matches[4]; Text = $plain }
}

function Install-LatestRelease {
    # Windows PowerShell 5.1 may still offer TLS 1.0 first, which GitHub refuses.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $headers = @{ 'User-Agent' = 'ChefBot updater'; 'Accept' = 'application/vnd.github+json' }

    $installed = Read-Version (Get-Item -LiteralPath (Join-Path $PSScriptRoot 'ChefBot.exe')).VersionInfo.ProductVersion
    $release = Invoke-RestMethod -UseBasicParsing -Headers $headers -Uri "https://api.github.com/repos/$Repository/releases/latest"
    $latest = Read-Version $release.tag_name
    if (-not $latest -or $latest.Label) {
        throw "GitHub's latest release, $($release.tag_name), isn't a version the updater installs. Update by hand: see Upgrading in ChefBot's help."
    }
    if ($installed -and -not $installed.Label -and $installed.Number -ge $latest.Number) {
        Write-Status 'Installed' $installed.Text "ChefBot $($installed.Text) is already the latest release."
        return
    }

    $name = "ChefBot-$($latest.Text)-win-x64.msi"
    $asset = @($release.assets | Where-Object { $_.name -eq $name })[0]
    if (-not $asset) {
        throw "The release $($latest.Text) has no $name to install. Update by hand: see Upgrading in ChefBot's help."
    }
    if ($asset.digest -notmatch '^sha256:([0-9a-fA-F]{64})$') {
        throw "GitHub gave no checksum for $name, so it wasn't installed. Update by hand: see Upgrading in ChefBot's help."
    }
    $expected = $Matches[1]
    if (-not $asset.browser_download_url.StartsWith("https://github.com/$Repository/releases/download/", [StringComparison]::OrdinalIgnoreCase)) {
        throw "$name isn't on ChefBot's release page, so it wasn't installed."
    }

    Write-Status 'Installing' $latest.Text "Downloading ChefBot $($latest.Text)."
    Remove-Item -LiteralPath $DownloadFolder -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Path $DownloadFolder | Out-Null
    $msi = Join-Path $DownloadFolder $name
    Invoke-WebRequest -UseBasicParsing -Headers @{ 'User-Agent' = 'ChefBot updater' } -Uri $asset.browser_download_url -OutFile $msi
    $actual = (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash
    if ($actual -ne $expected) {
        throw "The downloaded $name doesn't match GitHub's checksum, so it wasn't installed. Try again later."
    }

    Write-Status 'Installing' $latest.Text "Installing ChefBot $($latest.Text). ChefBot restarts when it is done."
    $process = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\msiexec.exe') -Wait -PassThru `
        -ArgumentList "/i `"$msi`" /qn /norestart /l*v `"$LogFile`""
    Remove-Item -LiteralPath $DownloadFolder -Recurse -Force -ErrorAction SilentlyContinue
    # 3010: installed, and Windows wants a restart for some other program's files; ChefBot itself is running.
    if ($process.ExitCode -notin 0, 3010) {
        throw "The installer stopped with code $($process.ExitCode), so ChefBot $($installed.Text) is still installed. Its log is $LogFile."
    }
    Write-Status 'Installed' $latest.Text "Installed ChefBot $($latest.Text)."
}

if ($Register) { Register-UpdateTask; return }
if ($Unregister) { Unregister-UpdateTask; return }

try {
    Install-LatestRelease
}
catch {
    Write-Status 'Failed' $null $_.Exception.Message
    exit 1
}
