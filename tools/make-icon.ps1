Add-Type -AssemblyName System.Drawing

$source = Join-Path $PSScriptRoot '..\Launchr\Assets\Launchr.png'
$destination = Join-Path $PSScriptRoot '..\Launchr\Assets\Launchr.ico'
$sizes = @(16, 32, 48, 256)
$original = [System.Drawing.Image]::FromFile($source)
$images = [System.Collections.Generic.List[byte[]]]::new()

try {
	foreach ($size in $sizes) {
		$bitmap = [System.Drawing.Bitmap]::new($size, $size)
		$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
		$memory = [System.IO.MemoryStream]::new()
		try {
			$graphics.Clear([System.Drawing.Color]::Transparent)
			$graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
			$graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
			$graphics.DrawImage($original, 0, 0, $size, $size)
			$bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
			$images.Add($memory.ToArray())
		} finally {
			$memory.Dispose()
			$graphics.Dispose()
			$bitmap.Dispose()
		}
	}
} finally {
	$original.Dispose()
}

$stream = [System.IO.File]::Create($destination)
$writer = [System.IO.BinaryWriter]::new($stream)
try {
	$writer.Write([uint16]0)
	$writer.Write([uint16]1)
	$writer.Write([uint16]$sizes.Count)
	$offset = 6 + 16 * $sizes.Count
	for ($index = 0; $index -lt $sizes.Count; $index++) {
		$size = $sizes[$index]
		$writer.Write([byte]($size % 256))
		$writer.Write([byte]($size % 256))
		$writer.Write([byte]0)
		$writer.Write([byte]0)
		$writer.Write([uint16]1)
		$writer.Write([uint16]32)
		$writer.Write([uint32]$images[$index].Length)
		$writer.Write([uint32]$offset)
		$offset += $images[$index].Length
	}
	foreach ($image in $images) { $writer.Write($image) }
} finally {
	$writer.Dispose()
}