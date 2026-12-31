<?php

// Checks over HTTP that the running service behaves as README.md says.

declare(strict_types=1);

require dirname(__DIR__) . '/vendor/autoload.php';

use setasign\Fpdi\Fpdi;
use setasign\Fpdi\PdfParser\StreamReader;

const SERVICE = 'http://127.0.0.1:8080';
const FOLDER = '/data/files';

/** Uploads the files and returns the status and body of the answer. Null removes a field from the form. */
function store(array $files, string $extension = 'pdf', array $changes = [], string $path = '/store'): array
{
    $form = [
        'name' => 'documenti/' . bin2hex(random_bytes(16)) . ".$extension",
        'schemes[0]' => 'app:///',
        'preferred' => 'app:///',
        ...$changes,
    ];
    foreach ($files as $index => $contents) {
        $form["files[$index]"] = new CURLStringFile($contents, 'originale');
    }
    $request = curl_init(SERVICE . $path);
    curl_setopt_array($request, [
        CURLOPT_POSTFIELDS => array_filter($form, fn(mixed $value) => $value !== null),
        CURLOPT_RETURNTRANSFER => true,
    ]);
    $body = curl_exec($request);
    return [curl_getinfo($request, CURLINFO_RESPONSE_CODE), $body, $form['name']];
}

/** Uploads files that the service must accept, then returns the stored document and removes it. */
function stored(array $files, string $extension = 'pdf', array $changes = []): string
{
    [$status, $uri, $name] = store($files, $extension, $changes);
    check($status === 201 && $uri === "app:///$name", "A valid upload answered $status: $uri");
    $contents = file_get_contents(FOLDER . "/$name");
    unlink(FOLDER . "/$name");
    return $contents;
}

function check(bool $condition, string $message): void
{
    if (!$condition) {
        fwrite(STDERR, "$message\n");
        exit(1);
    }
}

function refused(int $expected, string $case, array $answer): void
{
    check($answer[0] === $expected, "$case: expected $expected, received $answer[0].");
}

/** Returns the orientation of each page. */
function pages(string $pdf): array
{
    $reader = new Fpdi();
    $count = $reader->setSourceFile(StreamReader::createByString($pdf));
    return array_map(
        fn(int $page) => $reader->getTemplateSize($reader->importPage($page))['orientation'],
        range(1, $count),
    );
}

function image(callable $encode, int $width = 400, int $height = 200): string
{
    ob_start();
    $encode(imagecreatetruecolor($width, $height));
    return ob_get_clean();
}

/** Encrypts a PDF with a password. */
function locked(string $pdf): string
{
    $file = tempnam(sys_get_temp_dir(), 'pdf');
    file_put_contents($file, $pdf);
    exec('qpdf --encrypt user owner 256 -- --replace-input ' . escapeshellarg($file));
    $result = file_get_contents($file);
    unlink($file);
    return $result;
}

$document = new FPDF('P');
$document->AddPage();
$document->AddPage();
$pdf = $document->Output('S');
$jpeg = image(imagejpeg(...));
$png = image(imagepng(...));
$webp = image(imagewebp(...));
$docx = "PK\x03\x04synthetic word/document.xml";
$doc = "\xD0\xCF\x11\xE0\xA1\xB1\x1A\xE1" . mb_convert_encoding('WordDocument', 'UTF-16LE', 'UTF-8');

// Stored documents
check(stored([$pdf]) === $pdf, 'A lone PDF changed.');
check(stored([$doc], 'doc') === $doc, 'A lone DOC changed.');
check(stored([$docx], 'docx') === $docx, 'A lone DOCX changed.');
check(pages(stored([$jpeg])) === ['L'], 'A lone image did not become a PDF.');
check(pages(stored([$jpeg, $pdf, $png, $webp])) === ['L', 'P', 'P', 'L', 'L'], 'The files were not merged in order.');

// A phone stores a portrait photo as landscape pixels and a rotation.
$exif = "Exif\0\0MM\0\x2A\0\0\0\x08\0\x01\x01\x12\0\x03\0\0\0\x01\0\x06\0\0\0\0\0\0";
$photo = substr($jpeg, 0, 2) . "\xFF\xE1" . pack('n', strlen($exif) + 2) . $exif . substr($jpeg, 2);
check(pages(stored([$photo])) === ['P'], 'A photo was not turned upright.');
check(pages(stored([image(imagejpeg(...), 8160, 6120)])) === ['L'], 'A photo of 50 megapixels was refused.');

// Without credentials Drive fails, so the document goes to the next permitted root.
if (!getenv('VFS_DRIVE_REFRESH_TOKEN')) {
    check(stored([$pdf], changes: ['schemes[1]' => 'drive:///', 'preferred' => 'drive:///']) === $pdf, 'The fallback changed the document.');
    refused(503, 'No root available', store([$pdf], changes: ['schemes[0]' => 'drive:///', 'preferred' => 'drive:///']));
}
refused(503, 'Path outside the root', store([$pdf], changes: ['name' => '../fuori.pdf']));

// Invalid requests
refused(400, 'No name', store([$pdf], changes: ['name' => null]));
refused(400, 'No files', store([]));
refused(400, 'No roots', store([$pdf], changes: ['schemes[0]' => null]));
refused(400, 'Unknown root', store([$pdf], changes: ['schemes[0]' => 'ftp:///', 'preferred' => 'ftp:///']));
refused(400, 'Preferred root not permitted', store([$pdf], changes: ['preferred' => 'drive:///']));
refused(404, 'Unknown path', store([$pdf], path: '/altro'));
check(str_contains(get_headers(SERVICE . '/store')[0], '405'), 'GET was accepted.');

// Files that cannot produce the document
refused(422, 'Unsupported file', store(['testo']));
refused(422, 'Damaged image', store([substr($jpeg, 0, 200)]));
refused(422, 'Locked PDF with another file', store([locked($pdf), $jpeg]));
refused(422, 'Word with another file', store([$docx, $pdf]));
refused(422, 'Wrong extension', store([$pdf], 'docx'));

// Size limits
$limit = ini_parse_quantity(ini_get('upload_max_filesize'));
$largest = str_pad($pdf, $limit, "\0");
check(stored([$largest]) === $largest, 'A file of the largest size was refused.');
refused(413, 'File too large', store(["$largest\0"]));
$count = intdiv(ini_parse_quantity(ini_get('post_max_size')), $limit) + 1;
refused(413, 'Request too large', store(array_fill(0, $count, $largest)));

echo "The service follows its specification.\n";
