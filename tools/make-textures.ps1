# Turns the generated art in art/concepts into game-ready textures in the Unity project's Art/Textures:
# tiling albedo, normal maps, the cut-out graffiti decal and the grime atlas.
$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot\TexTool.cs" -ReferencedAssemblies System.Drawing
$src = Join-Path $PSScriptRoot '..\art\concepts' | Resolve-Path
$dst = Join-Path $PSScriptRoot '..\GHURI-Rooftop-Run\Assets\_Project\Art\Textures' | Resolve-Path

# name, source file, tile vertically as well, normal strength, height blur radius
$tiles = @(
    @('roof_concrete',   'tex-roof-concrete.jpg', $true,  5.0, 2),
    @('floor_terrazzo',  'floor-terrazzo.png',    $true,  3.0, 1),
    @('floor_terracotta','floor-terracotta.png',  $true,  7.0, 2),
    @('wall_brick',      'wall-brick.png',        $true,  7.0, 2),
    @('wall_concrete',   'wall-concrete.png',     $false, 5.0, 2),
    @('plaster',         'tex-plaster.png',       $true,  4.0, 2)
)
foreach ($t in $tiles) {
    $albedo = "$dst\$($t[0])_tile.png"
    [TexTool]::Tile("$src\$($t[1])", $albedo, 1024, 0.18, $t[2], 0.03)
    [TexTool]::Normal($albedo, "$dst\$($t[0])_nrm.png", 512, $t[3], $t[4])
    "made $($t[0])"
}
# facade.png is used as is (it only repeats sideways, floors stack via UVs), so it just needs a normal map
[TexTool]::Normal("$dst\facade.png", "$dst\facade_nrm.png", 512, 5.0, 2)
[TexTool]::Decal("$src\ghuri-graffiti.png", "$dst\graffiti_ghuri.png", 512, 0.07, 0.22)
[TexTool]::Grime("$dst\grime_atlas.png", 1024)
"made facade normal, graffiti decal and grime atlas"
