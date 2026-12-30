<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

use InvalidArgumentException;
use Richie314\SimpleVirtualFS\UploadedFiles;

/** A valid upload form: the files to combine, the name of the document and where it may be stored. */
final readonly class UploadRequest
{
    /**
     * @param string $name Relative destination path, which the caller supplies separately from the original filenames.
     * @param non-empty-list<string> $files Contents of the uploaded files, in the order wanted in the document.
     * @param non-empty-list<StorageRoot> $roots Permitted archives, starting with the preferred one.
     */
    private function __construct(public string $name, public array $files, public array $roots)
    {
    }

    /**
     * @param array<string, mixed> $fields The form fields, as in $_POST.
     * @param array<string, mixed> $uploads The file fields, as in $_FILES.
     * @throws HttpException If a field is missing or invalid.
     */
    public static function fromForm(array $fields, array $uploads): self
    {
        $name = $fields['name'] ?? null;
        if (!is_string($name) || $name === '') {
            throw new HttpException(400, 'Indica un nome relativo per il documento.');
        }
        return new self(
            $name,
            self::readFiles($uploads['files'] ?? null),
            self::readRoots($fields['schemes'] ?? null, $fields['preferred'] ?? null),
        );
    }

    /** The extension of the name selects the document to produce. */
    public function extension(): string
    {
        return pathinfo($this->name, PATHINFO_EXTENSION);
    }

    /** @return non-empty-list<string> */
    private static function readFiles(?array $field): array
    {
        try {
            $files = UploadedFiles::fromField($field);
        } catch (InvalidArgumentException $error) {
            throw new HttpException(400, 'File allegati non validi.', $error);
        }
        if ($files === []) {
            throw new HttpException(400, 'Allega almeno un file.');
        }
        if (array_any($files, fn(array $file) => $file['error'] === UPLOAD_ERR_INI_SIZE)) {
            throw new HttpException(413, 'Un file allegato supera la dimensione massima.');
        }
        if (array_any($files, fn(array $file) => $file['error'] !== UPLOAD_ERR_OK)) {
            throw new HttpException(400, 'Un file allegato manca o è incompleto.');
        }
        return array_map(file_get_contents(...), array_column($files, 'tmp_name'));
    }

    /**
     * Puts the preferred archive first and lists each permitted one only once.
     *
     * @return non-empty-list<StorageRoot>
     */
    private static function readRoots(mixed $schemes, mixed $preferred): array
    {
        if (!is_array($schemes) || !in_array($preferred, $schemes, true)) {
            throw new HttpException(400, 'Selezione degli archivi non valida.');
        }
        $roots = [];
        foreach ([$preferred, ...array_values($schemes)] as $scheme) {
            $root = is_string($scheme) ? StorageRoot::tryFrom($scheme) : null;
            if ($root === null) {
                throw new HttpException(400, 'Archivio non supportato.');
            }
            if (!in_array($root, $roots, true)) {
                $roots[] = $root;
            }
        }
        return $roots;
    }
}
