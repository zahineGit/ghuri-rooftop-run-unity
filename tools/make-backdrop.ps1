param([string]$Src="$PSScriptRoot\..\art\concepts\skyline-backdrop.jpg",[string]$Dst="$PSScriptRoot\..\GHURI-Rooftop-Run\Assets\_Project\Art\Textures\skyline_backdrop.jpg")
# Paints out the birds and makes the side strips tile. The work happens in BackdropTool.cs.
# The split fractions and overlap passed to Run must agree with the STRIP_/SPLIT_ values in GhuriBackdrop.shader.
Add-Type -AssemblyName System.Drawing
if (-not ([System.Management.Automation.PSTypeName]'BackdropTool').Type) { Add-Type -Path "$PSScriptRoot\BackdropTool.cs" -ReferencedAssemblies System.Drawing }
# boxes around the birds, in painting pixels: x0,y0,x1,y1,threshold
$boxes = "488,140,672,207,34;592,198,642,226,34;488,198,522,222,34;1062,188,1185,262,34"
[BackdropTool]::Run($Src, $Dst, 0.32, 0.64, 64, $boxes)
