<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

/**
 * Rewrites PDFs so that the PDF library can import them.
 * The library reads neither compressed object streams nor encrypted files, and it drops annotations and form fields.
 */
final readonly class PdfNormalizer
{
    private const int TIMEOUT_SECONDS = 15;

    /** The exit status of qpdf when it repaired the file or found only minor problems. */
    private const int WARNINGS = 3;

    /**
     * @param string $source Path of the PDF to read.
     * @param string $destination Path of the PDF to write.
     * @throws HttpException If the PDF is damaged or needs a password.
     */
    public function normalize(string $source, string $destination): void
    {
        $command = [
            'timeout', (string) self::TIMEOUT_SECONDS,
            'qpdf', '--decrypt', '--object-streams=disable', '--generate-appearances', '--flatten-annotations=all',
            $source, $destination,
        ];
        $silent = [['file', '/dev/null', 'r'], ['file', '/dev/null', 'w'], ['file', '/dev/null', 'w']];
        $process = proc_open($command, $silent, $pipes);
        $status = $process === false ? -1 : proc_close($process);
        if ($status !== 0 && $status !== self::WARNINGS) {
            throw new HttpException(422, 'PDF protetto da password o danneggiato.');
        }
    }
}
