<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

use Richie314\SimpleVirtualFS\Media;
use Richie314\SimpleVirtualFS\VirtualFilesystem;
use Throwable;

/** Turns the uploaded files into the single document to store. */
final readonly class DocumentBuilder
{
    public function __construct(
        private ImageNormalizer $images = new ImageNormalizer(),
        private PdfNormalizer $pdfs = new PdfNormalizer(),
    ) {
    }

    /**
     * A lone PDF or Word file keeps its original bytes, while images and multiple PDFs become one PDF in upload order.
     *
     * @param non-empty-list<string> $files Contents of the uploaded files.
     * @param string $extension Extension of the document to produce: pdf, doc or docx.
     * @throws HttpException If the files cannot produce that document.
     */
    public function build(array $files, string $extension): string
    {
        $types = array_map(FileType::detect(...), $files);
        if (in_array(null, $types, true)) {
            throw new HttpException(422, 'Formato del file non supportato.');
        }
        if (count($files) === 1 && $types[0]->extension() === $extension) {
            return $files[0];
        }
        if ($extension !== 'pdf' || array_any($types, fn(FileType $type) => !in_array($type, [FileType::Pdf, FileType::Image], true))) {
            throw new HttpException(422, 'Allega un solo file Word, oppure soltanto PDF e immagini.');
        }

        try {
            return $this->combine($files, $types);
        } catch (HttpException $error) {
            throw $error;
        } catch (Throwable $error) {
            // The libraries failed on a file that looked valid, and their messages can contain private paths.
            throw new HttpException(422, 'Impossibile elaborare i file allegati.', $error);
        }
    }

    /**
     * Converts each file to a PDF in a private temporary directory, then merges them.
     *
     * @param non-empty-list<string> $files
     * @param non-empty-list<FileType> $types
     */
    private function combine(array $files, array $types): string
    {
        $directory = sys_get_temp_dir() . '/upload-' . bin2hex(random_bytes(12));
        mkdir($directory, 0700);
        try {
            $staging = new VirtualFilesystem();
            $staging->mountLocal('upload', $directory);
            $media = new Media($staging);
            $pdfs = [];
            foreach ($files as $index => $contents) {
                $pdf = "$index.pdf";
                if ($types[$index] === FileType::Image) {
                    $staging->write("upload:///$index.jpg", $this->images->normalize($contents));
                    $media->imagesToPdf(["upload:///$index.jpg"], "upload:///$pdf");
                } else {
                    $staging->write("upload:///$index.source.pdf", $contents);
                    $this->pdfs->normalize("$directory/$index.source.pdf", "$directory/$pdf");
                }
                $pdfs[] = "upload:///$pdf";
            }

            if (count($pdfs) === 1) {
                return $staging->read($pdfs[0]);
            }
            $media->mergePdfs($pdfs, 'upload:///merged.pdf');
            return $staging->read('upload:///merged.pdf');
        } finally {
            array_map(unlink(...), glob("$directory/*"));
            rmdir($directory);
        }
    }
}
