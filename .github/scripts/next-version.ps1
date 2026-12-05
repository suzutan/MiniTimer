# Compute the next SemVer version from Conventional Commits since the latest vX.Y.Z tag.
#   BREAKING CHANGE footer or "type!:" -> major
#   feat                                -> minor
#   fix, perf                           -> patch
#   anything else                       -> no release
# With no tag yet, the first release is $InitialVersion.
# Writes version=<X.Y.Z> and release=<true|false> to $GITHUB_OUTPUT when it is set.
param(
  [string]$InitialVersion = '1.0.0'
)
$ErrorActionPreference = 'Stop'

$last = git tag --list 'v*' --sort=-v:refname |
  Where-Object { $_ -match '^v\d+\.\d+\.\d+$' } |
  Select-Object -First 1

if (-not $last) {
  $version = $InitialVersion
  $release = $true
} else {
  $bump = 0  # 0 none, 1 patch, 2 minor, 3 major
  foreach ($sha in @(git rev-list "$last..HEAD")) {
    $message = (git log -1 --format=%B $sha) -join "`n"
    $subject = ($message -split "`n")[0]
    if ($subject -match '^\w+(\([^)]*\))?!:' -or $message -match '(?m)^BREAKING[ -]CHANGE:') {
      $bump = 3
    } elseif ($subject -match '^feat(\([^)]*\))?:') {
      $bump = [Math]::Max($bump, 2)
    } elseif ($subject -match '^(fix|perf)(\([^)]*\))?:') {
      $bump = [Math]::Max($bump, 1)
    }
  }

  $major, $minor, $patch = $last.TrimStart('v').Split('.') | ForEach-Object { [int]$_ }
  switch ($bump) {
    3 { $major++; $minor = 0; $patch = 0 }
    2 { $minor++; $patch = 0 }
    1 { $patch++ }
  }
  $version = "$major.$minor.$patch"
  $release = $bump -gt 0
}

$releaseText = "$release".ToLowerInvariant()
Write-Host "latest tag: $(if ($last) { $last } else { '(none)' }) -> version: $version, release: $releaseText"
if ($env:GITHUB_OUTPUT) {
  "version=$version" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
  "release=$releaseText" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
}
