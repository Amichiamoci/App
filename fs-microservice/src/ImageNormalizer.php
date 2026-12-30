<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

use GdImage;

/** Prepares photos for the PDF library, which ignores camera rotation and rejects some PNGs. */
final readonly class ImageNormalizer
{
    /** Longest side of a stored image, which fills an A4 page at 300 dpi. */
    private const int MAX_SIDE = 3508;

    /** Largest image that fits in PHP's memory limit once decoded. */
    private const int MAX_PIXELS = 50_000_000;

    private const int JPEG_QUALITY = 88;

    private const int WHITE = 0xFFFFFF;

    /**
     * Returns an upright JPEG of a reasonable size.
     *
     * @throws HttpException If the image is damaged or too large.
     */
    public function normalize(string $contents): string
    {
        [$width, $height, $type] = getimagesizefromstring($contents);
        if ($width * $height > self::MAX_PIXELS) {
            throw new HttpException(422, 'Immagine troppo grande.');
        }
        $source = @imagecreatefromstring($contents);
        if ($source === false) {
            throw new HttpException(422, 'Immagine non leggibile.');
        }

        $image = $this->resize($source, $width, $height);
        // Free the original pixels before the rotation needs another copy.
        unset($source);
        if ($type === IMAGETYPE_JPEG) {
            $image = $this->straighten($image, $this->orientation($contents));
        }

        ob_start();
        imagejpeg($image, null, self::JPEG_QUALITY);
        return ob_get_clean();
    }

    private function resize(GdImage $source, int $width, int $height): GdImage
    {
        $scale = min(1, self::MAX_SIDE / max($width, $height));
        $targetWidth = max(1, (int) round($width * $scale));
        $targetHeight = max(1, (int) round($height * $scale));
        // The white canvas replaces transparency, which JPEG does not support.
        $image = imagecreatetruecolor($targetWidth, $targetHeight);
        imagefill($image, 0, 0, self::WHITE);
        imagecopyresampled($image, $source, 0, 0, 0, 0, $targetWidth, $targetHeight, $width, $height);
        return $image;
    }

    /** Applies one of the eight EXIF orientations. */
    private function straighten(GdImage $image, int $orientation): GdImage
    {
        if (in_array($orientation, [2, 4, 5, 7], true)) {
            imageflip($image, $orientation === 4 ? IMG_FLIP_VERTICAL : IMG_FLIP_HORIZONTAL);
        }
        // GD rotates counterclockwise.
        $angle = match ($orientation) {
            3 => 180,
            5, 8 => 90,
            6, 7 => 270,
            default => 0,
        };
        return $angle === 0 ? $image : imagerotate($image, $angle, self::WHITE);
    }

    private function orientation(string $jpeg): int
    {
        $stream = fopen('php://memory', 'r+b');
        fwrite($stream, $jpeg);
        rewind($stream);
        $exif = @exif_read_data($stream);
        fclose($stream);
        return (int) ($exif['Orientation'] ?? 1);
    }
}
