$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
[xml]$svg=Get-Content -Raw Assets\SwissCut.svg
$sizes=16,20,24,32,40,48,64,96,128,256
$entries=@()
foreach ($size in $sizes) {
    $v=[Windows.Media.DrawingVisual]::new()
    $ctx=$v.RenderOpen()
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new($size/256,$size/256))
    foreach ($shape in $svg.svg.path) {
        $ctx.DrawGeometry([Windows.Media.BrushConverter]::new().ConvertFromString($shape.fill),$null,[Windows.Media.Geometry]::Parse($shape.d))
    }
    $ctx.Pop()
    $ctx.Close()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($v)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $m=[IO.MemoryStream]::new()
    $png.Save($m)
    $entries+=,($m.ToArray())
}
[IO.File]::WriteAllBytes("$PWD\Assets\SwissCut.png",$entries[-1])
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PWD\Assets\SwissCut.ico"))
$writer.Write([int]65536)
$writer.Write([int16]$sizes.Count)
$offset=6+16*$sizes.Count
for($i=0;$i -lt $sizes.Count;$i++){
    $writer.Write([int](257*($sizes[$i]%256)))
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int]$entries[$i].Length)
    $writer.Write([int]$offset)
    $offset+=$entries[$i].Length
}
foreach($e in $entries){$writer.Write([byte[]]$e)}
$writer.Dispose()
