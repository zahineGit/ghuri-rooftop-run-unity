param([string]$Src="D:\ghuri\art\concepts\skyline-backdrop.jpg",[string]$Dst="D:\ghuri\GHURI-Rooftop-Run\Assets\_Project\Art\Textures\skyline_backdrop.jpg")
# Removes the painted birds and makes the side strips loop (see BackdropTool.cs).
Add-Type -AssemblyName System.Drawing
if (-not ([System.Management.Automation.PSTypeName]'BackdropTool').Type) { Add-Type -Path "$PSScriptRoot\BackdropTool.cs" -ReferencedAssemblies System.Drawing }
# bird boxes: x0,y0,x1,y1,threshold (painting pixels)
$boxes = "488,140,672,207,34;592,198,642,226,34;488,198,522,222,34;1062,188,1185,262,34"
[BackdropTool]::Run($Src, $Dst, 0.32, 0.64, 64, $boxes)
