<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

/** The kinds of file that the service accepts. */
enum FileType
{
    case Pdf;
    case Doc;
    case Docx;
    case Image;

    /** Recognizes a file by its contents, because the browser controls its name and media type. */
    public static function detect(string $contents): ?self
    {
        return match (true) {
            str_starts_with($contents, '%PDF-') => self::Pdf,
            // Office formats share their container, so look for the entry that only Word writes.
            str_starts_with($contents, "PK\x03\x04") && str_contains($contents, 'word/document.xml') => self::Docx,
            str_starts_with($contents, "\xD0\xCF\x11\xE0\xA1\xB1\x1A\xE1")
                && str_contains($contents, mb_convert_encoding('WordDocument', 'UTF-16LE', 'UTF-8')) => self::Doc,
            in_array(@getimagesizefromstring($contents)[2] ?? null, [IMAGETYPE_JPEG, IMAGETYPE_PNG, IMAGETYPE_WEBP], true) => self::Image,
            default => null,
        };
    }

    /** Returns the extension of a stored document, or null for images, which are always converted. */
    public function extension(): ?string
    {
        return match ($this) {
            self::Pdf => 'pdf',
            self::Doc => 'doc',
            self::Docx => 'docx',
            self::Image => null,
        };
    }
}
