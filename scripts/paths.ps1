# Where everything goes, shared by the installer and the uninstaller.
#
# Dot-sourced by both, and that is deliberate rather than tidy: an uninstaller has to look
# in exactly the places the installer wrote to, so the two agreeing is a correctness
# property. Two copies of this arithmetic would drift, and the failure would be an
# uninstall that reports "nothing found" on a machine that plainly has it installed.
#
# ASCII only, on purpose: PowerShell 5.1 reads a UTF-8 file with no BOM as ANSI.

# Never a literal "C:\Program Files". The physical folder is not translated - Windows has
# not localised it since Vista, only the name the Explorer displays - but it does move: a
# Windows installed on another drive, and WOW64. TIA Portal is 64-bit only, so this must
# resolve to the 64-bit Program Files even when a 32-bit PowerShell is asking.
function ProgramFiles64
{
    if ($env:ProgramW6432) { return $env:ProgramW6432 }

    return $env:ProgramFiles
}

# Core.InstallPaths.Root, by the same two rules Core uses. PLC_FRAMEWORK_HOME wins, so a
# run without elevation can install into a staging folder the Add-In will also look in.
#
# Written in full and with no backslash at the end, which robocopy takes for an escaped quote when
# the path has a space. A * or a quote in it stops the script here, before anything is touched.
function InstallRoot
{
    if ($env:PLC_FRAMEWORK_HOME) {
        try { $root = [IO.Path]::GetFullPath($env:PLC_FRAMEWORK_HOME) }
        catch { throw "PLC_FRAMEWORK_HOME is not a path Windows accepts: " + $_.Exception.InnerException.Message }

        if ($root -eq [IO.Path]::GetPathRoot($root)) { return $root }

        return $root.TrimEnd("\")
    }

    return Join-Path (ProgramFiles64) "PLC-Framework"
}

# Why the installer may not empty that folder nor the uninstaller delete it, or nothing when they
# may: it is not there, it is empty, or it holds one of our applications. PLC_FRAMEWORK_HOME is
# typed by hand, and pointed at a folder of somebody's own files both would delete them without a
# question.
#
# The applications are what tells, so they are the first thing copied and the last deleted: a run
# cut short leaves a folder that the next one still knows.
function FolderProblem($folder)
{
    if (-not (Test-Path -LiteralPath $folder)) { return }
    if (Test-Path -LiteralPath $folder -PathType Leaf) { return "is a file, not a folder." }

    try { $items = @(Get-ChildItem -LiteralPath $folder -Force -ErrorAction Stop) }
    catch { return "cannot be read: " + $_.Exception.Message }

    if ($items.Count -eq 0) { return }
    if (@($items | Where-Object { -not $_.PSIsContainer -and $_.Name -like "PLC-Framework.*.exe" }).Count -gt 0) { return }

    return "holds files and no PLC-Framework application, so it does not look like ours."
}

# The same words from both, with what the script did not do.
function RefuseFolder($folder, $problem, $outcome)
{
    Write-Host ("`n   {0}" -f $folder) -ForegroundColor Red
    Write-Host ("   {0}" -f $problem) -ForegroundColor Red
    Write-Host ("   {0}" -f $outcome) -ForegroundColor Red

    if ($env:PLC_FRAMEWORK_HOME) {
        Write-Host "   The PLC_FRAMEWORK_HOME variable names it: check that it is the folder you mean." -ForegroundColor Red
    }
    else {
        Write-Host "   If nothing in it is worth keeping, delete it by hand." -ForegroundColor Red
    }
}

# Core.InstallPaths.UserRoot. Per user, and never touched by the installer: whichever
# application first writes a secret creates it, which is what keeps it in the profile of the
# engineer who owns the secret rather than in the administrator's.
function UserRoot
{
    return Join-Path $env:LOCALAPPDATA "PLC-Framework"
}

# Roaming, not Local, and UserAddIns, not AddIns. Both are easy to get wrong and both fail
# silently: TIA simply never shows the Add-In.
function AddInFolder($portal, $scope, $installRoot)
{
    if ($scope -eq "Machine") {
        $root = $installRoot
        if (-not $root) { $root = Join-Path (ProgramFiles64) "Siemens\Automation" }

        return Join-Path $root "$portal\AddIns"
    }

    return Join-Path $env:AppData "Siemens\Automation\$portal\UserAddIns"
}

# The scope belongs to the TIA VERSION, not to the run, so a single setting for all of them
# would be wrong for at least one:
#
#   V20     <ProgramFiles>\Siemens\Automation\Portal V20\AddIns       machine-wide
#   V21     %AppData%\Siemens\Automation\Portal V21\UserAddIns        per user
#   V21.1   %AppData%\Siemens\Automation\Portal V21.1\UserAddIns      per user
#
# V20 and V21 are stated by the maintainer as how TIA installs, V21.1 was read off one machine
# (2026-12-24), and none was measured across machines - so if an Add-In fails to appear on a
# station, this table is the first thing to doubt.
function Targets
{
    return @(
        @{ Package = "PLC-Framework.V20.addin";   Portal = "Portal V20";   Scope = "Machine" },
        @{ Package = "PLC-Framework.V21.addin";   Portal = "Portal V21";   Scope = "User"    },
        @{ Package = "PLC-Framework.V21.1.addin"; Portal = "Portal V21.1"; Scope = "User"    }
    )
}

function IsElevated
{
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal $identity

    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# The .cmd sitting beside whichever .ps1 is running. The two scripts ship under different
# names - step2-deploy-vm.cmd in the repo, install.cmd in the release - so a message that
# named one of them would be wrong in the other. Deriving it costs a line and is never wrong.
function Launcher($scriptPath)
{
    return [IO.Path]::GetFileNameWithoutExtension($scriptPath) + ".cmd"
}

# Walks up from a starting folder until one of $names is found beside it.
#
# Every script here has been moved at least once - scripts\ into scripts\deploy\, the
# PowerShell into the archive's .installer\ - and each move broke a Split-Path that had the
# depth written into it. Searching upwards costs a loop and survives the next rearrangement,
# which is the only thing that can be said for certain about a folder layout.
function FindUp($from, $names)
{
    $dir = $from

    while ($dir) {
        foreach ($name in $names) {
            $candidate = Join-Path $dir $name
            if (Test-Path $candidate) { return $candidate }
        }

        $parent = Split-Path $dir -Parent
        if ($parent -eq $dir) { break }

        $dir = $parent
    }

    return $null
}

# The repository root, found by the solution file rather than by counting folders.
function RepoRoot($from)
{
    $solution = FindUp $from @("TIA-Portal-Add-Ins.slnx")
    if (-not $solution) { throw "Could not find TIA-Portal-Add-Ins.slnx above $from." }

    return Split-Path $solution -Parent
}
