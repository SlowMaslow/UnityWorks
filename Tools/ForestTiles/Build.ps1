param([string]$Destination="Library/ForestReview")
$ErrorActionPreference="Stop"
Add-Type -Path "$PSScriptRoot/ForestTiles.cs" -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.ComponentModel.Primitives,System.Private.Windows.Core,System.Private.Windows.GdiPlus,System.Collections
New-Item -ItemType Directory -Force Library/ForestReview | Out-Null
[ForestTiles]::Build($Destination)
