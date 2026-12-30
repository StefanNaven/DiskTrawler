$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $projectRoot 'release/DiskTrawler.exe')).ProductVersion
$savedSha = $env:GITHUB_SHA
$savedRepo = $env:GH_REPO
$env:GITHUB_SHA = '0123456789012345678901234567890123456789'
$env:GH_REPO = 'StefanNaven/DiskTrawler'
$global:diskTrawlerTestMode = ''
$global:diskTrawlerTestCalls = [System.Collections.Generic.List[string]]::new()
function gh {
    $call = $args -join ' '
    $global:diskTrawlerTestCalls.Add($call)
    $global:LASTEXITCODE = 0
    if ($call -like 'api --paginate*') {
        if ($global:diskTrawlerTestMode -eq 'published') { return ('[[{"tag_name":"v' + $version + '","draft":false}]]') }
        if ($global:diskTrawlerTestMode -eq 'resume-draft') { return ('[[{"tag_name":"v' + $version + '","draft":true}]]') }
        if (@($global:diskTrawlerTestCalls | Where-Object { $_ -like 'release upload*' }).Count) {
            $assets = foreach ($name in @('DiskTrawler-windows-x64.zip','DiskTrawler.exe','SHA256SUMS.txt')) {
                $digest = 'sha256:' + (Get-FileHash -LiteralPath (Join-Path $projectRoot "release/$name") -Algorithm SHA256).Hash.ToLowerInvariant()
                if ($global:diskTrawlerTestMode -eq 'digest-failure') { $digest = 'sha256:wrong' }
                @{ name=$name; state='uploaded'; digest=$digest }
            }
            return ('[[' + (@{tag_name="v$version";draft=$true;assets=@($assets)} | ConvertTo-Json -Depth 4 -Compress) + ']]')
        }
        return '[[]]'
    }
    if ($call -like 'api *git/matching-refs*') { return '[]' }
    if ($call -like 'release create*') { return }
    if ($call -like 'release view*') { return '123' }
    if ($call -like 'release upload*') {
        if ($global:diskTrawlerTestMode -eq 'upload-failure') { $global:LASTEXITCODE = 1 }
        return
    }
    if ($call -like 'api *releases/123') {
        $assets = foreach ($name in @('DiskTrawler-windows-x64.zip','DiskTrawler.exe','SHA256SUMS.txt')) {
            $digest = 'sha256:' + (Get-FileHash -LiteralPath (Join-Path $projectRoot "release/$name") -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($global:diskTrawlerTestMode -eq 'digest-failure') { $digest = 'sha256:wrong' }
            @{ name=$name; state='uploaded'; digest=$digest }
        }
        return (@{tag_name="v$version";draft=$true;assets=@($assets)} | ConvertTo-Json -Depth 4 -Compress)
    }
    if ($call -like 'release edit*') { return }
    throw "Oväntat gh-anrop: $call"
}
try {
    foreach ($mode in @('success','resume-draft','published','upload-failure','digest-failure')) {
        $global:diskTrawlerTestMode = $mode
        $global:diskTrawlerTestCalls.Clear()
        $failed = $false
        try { & (Join-Path $projectRoot 'publish-release.ps1') -Version $version -Prerelease $true } catch { $failed = $true; if ($mode -in @('success','resume-draft')) { throw } }
        $edits = @($global:diskTrawlerTestCalls | Where-Object { $_ -like 'release edit*--draft=false*' })
        if ($mode -in @('success','resume-draft')) {
            if ($failed -or $edits.Count -ne 1 -or $edits[0] -notlike '*--draft=false*--prerelease=true*--latest=false*') { throw 'Komplett uppladdning publicerades inte korrekt.' }
            $create = $global:diskTrawlerTestCalls.FindIndex([Predicate[string]]{param($x) $x -like 'release create*--draft*'})
            $upload = $global:diskTrawlerTestCalls.FindIndex([Predicate[string]]{param($x) $x -like 'release upload*'})
            if ($mode -eq 'success' -and ($create -lt 0 -or $upload -le $create)) { throw 'Filer måste laddas upp till ett utkast.' }
            if ($mode -eq 'resume-draft' -and !@($global:diskTrawlerTestCalls | Where-Object { $_ -like 'release edit*--target*' }).Count) { throw 'Återupptaget utkast måste peka på aktuell källkod.' }
        } elseif (!$failed -or $edits.Count -ne 0) { throw "Publiceringen stoppades inte för $mode" }
        Write-Output "OK (simulerad GitHub): $mode"
    }
} finally {
    $env:GITHUB_SHA = $savedSha
    $env:GH_REPO = $savedRepo
}
