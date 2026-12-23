# Local development input only. Never include the generated JSON in either release.
param([Parameter(Mandatory)][string]$GamePath, [Parameter(Mandatory)][string]$OutputPath)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GamePath).Path
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'MonoGame.Framework.dll'))
$content=[Microsoft.Xna.Framework.Content.ContentManager]::new(
    [Microsoft.Xna.Framework.GameServiceContainer]::new(),(Join-Path $root Content))
try {
    $files=Get-ChildItem -LiteralPath (Join-Path $root 'Content\Characters\Dialogue') -Filter '*.xnb' |
        Where-Object {$_.BaseName -notmatch '\.'} | Sort-Object Name
    $entries=foreach($file in $files){
        $asset="Characters/Dialogue/$($file.BaseName)"
        $english=$content.Load[System.Collections.Generic.Dictionary[string,string]]($asset)
        $chinese=$content.Load[System.Collections.Generic.Dictionary[string,string]]("$asset.zh-CN")
        foreach($pair in $english.GetEnumerator()){
            if($pair.Value){
                [PSCustomObject]@{npc=$file.BaseName;key=$pair.Key;en=$pair.Value;zh=$chinese[$pair.Key]}
            }
        }
    }
    $entries | ConvertTo-Json -Compress -Depth 3 | Set-Content -LiteralPath $OutputPath -Encoding utf8
    Write-Output "$($files.Count) dialogue files, $($entries.Count) records"
} finally {$content.Dispose()}
