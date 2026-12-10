# Downloads the CC0 Kenney files used by the art pass into game/Assets/_Game/Resources.
# Source: a pinned commit of the Kenney mirror already cited in KenneyFurniture/SOURCE-LICENSE.md.
$ErrorActionPreference = 'Stop'
$base = 'https://raw.githubusercontent.com/ETdoFresh/kenney.nl/45df48c4d45f8716216b1a9e22df0b69cd9f5932'
$resources = Join-Path $PSScriptRoot '..\game\Assets\_Game\Resources'

$sets = @(
    @{ Folder = 'KenneyNature'; Kit = 'kenney_natureKit_2.1'; Source = 'Models/FBX%20format'; Ext = 'fbx'; Title = 'Kenney Nature Kit 2.1'; Page = 'https://kenney.nl/assets/nature-kit';
       Files = 'tree_default','tree_oak','tree_detailed','tree_fat','tree_small','tree_simple','plant_bush','plant_bushDetailed','plant_bushLarge','flower_redA','flower_yellowA','flower_purpleA','flower_redB','flower_yellowB','rock_smallA','rock_smallC' },
    @{ Folder = 'KenneyFurniture'; Kit = 'furniturekit_updated'; Source = 'Models/FBX%20format'; Ext = 'fbx'; Title = ''; Page = '';
       Files = 'rugRounded','rugDoormat','lampSquareCeiling','kitchenCabinetDrawer','loungeChair','tableGlass','bookcaseClosedWide','bookcaseOpen','deskCorner','kitchenCoffeeMachine','speakerSmall','kitchenBar','kitchenBarEnd','tableRound','chair' },
    @{ Folder = 'KenneyFood'; Kit = 'foodKit_v1.2'; Source = 'Models/FBX%20format'; Ext = 'fbx'; Title = 'Kenney Food Kit 1.2'; Page = 'https://kenney.nl/assets/food-kit';
       Files = 'cupTea','donut','croissant','cookie','plate' },
    @{ Folder = 'KenneyCars'; Kit = 'carkit_v1.4'; Source = 'Models/FBX%20format'; Ext = 'fbx'; Title = 'Kenney Car Kit 1.4'; Page = 'https://kenney.nl/assets/car-kit';
       Files = 'sedan','taxi','van','delivery','suv','hatchbackSports','wheelDefault','tractor','ambulance' },
    @{ Folder = 'Emotes'; Kit = 'kenney_emotespack'; Source = 'PNG/Vector/Style%203'; Ext = 'png'; Title = 'Kenney Emotes Pack (Vector, Style 3)'; Page = 'https://kenney.nl/assets/emotes-pack';
       Files = 'emote_faceHappy','emote_heart','emote_dots3' },
    @{ Folder = 'Audio'; Kit = 'kenney_interfacesounds'; Source = 'Audio'; Ext = 'ogg'; Title = 'Kenney Interface Sounds'; Page = 'https://kenney.nl/assets/interface-sounds';
       Files = 'maximize_006','confirmation_002' }
)

$downloaded = 0
foreach ($set in $sets) {
    $folder = Join-Path $resources $set.Folder
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    foreach ($name in $set.Files) {
        $target = Join-Path $folder ($name + '.' + $set.Ext)
        if (Test-Path $target) { continue }
        $url = $base + '/' + $set.Kit + '/' + $set.Source + '/' + $name + '.' + $set.Ext
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $target
        $downloaded++
    }
    $license = Join-Path $folder 'SOURCE-LICENSE.md'
    if ($set.Title -ne '' -and -not (Test-Path $license)) {
        $text = "# $($set.Title) (selected files)`n`nAuthor: Kenney ($($set.Page)). License: Creative Commons Zero (CC0 1.0), https://creativecommons.org/publicdomain/zero/1.0/. Commercial use allowed, attribution optional.`n`nDownloaded file by file from the pinned mirror $base/$($set.Kit) (its License.txt states CC0).`n`nFiles: $($set.Files -join ', ').`n"
        [System.IO.File]::WriteAllText($license, $text, (New-Object System.Text.UTF8Encoding($false)))
    }
}
Write-Host "Kenney assets ready ($downloaded downloaded)."
