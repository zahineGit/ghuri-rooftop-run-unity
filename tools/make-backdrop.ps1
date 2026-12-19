param([string]$Concepts = (Join-Path (Split-Path $PSScriptRoot -Parent) 'art\concepts'),
      [string]$Out = (Join-Path (Split-Path $PSScriptRoot -Parent) 'GHURI-Rooftop-Run\Assets\_Project\Art\Textures'))
# Prepares the three district skylines: paints out the birds and the sun, and makes each painting loop end to
# end. The work happens in BackdropTool.cs. The overlap passed to RunLoop sets the loop start, which must
# agree with LOOP_START in GhuriBackdrop.shader.
Add-Type -AssemblyName System.Drawing
if (-not ([System.Management.Automation.PSTypeName]'BackdropTool').Type) { Add-Type -Path (Join-Path $PSScriptRoot 'BackdropTool.cs') -ReferencedAssemblies System.Drawing }
# boxes around the birds, in painting pixels: x0,y0,x1,y1,threshold
$boxes = "488,140,672,207,34;592,198,642,226,34;488,198,522,222,34;1062,188,1185,262,34"
$sun = "380,150,720,320"   # where to look for the painted sun
foreach ($n in 'backdrop', 'oldtown', 'market') {
    "== $n"
    [BackdropTool]::RunLoop((Join-Path $Concepts "skyline-$n.jpg"), (Join-Path $Out "skyline_$n.jpg"), 96, $boxes, $sun)
}
