<?php

declare(strict_types=1);

require dirname(__DIR__) . '/vendor/autoload.php';

use Amichiamoci\FsMicroservice\DocumentBuilder;
use Amichiamoci\FsMicroservice\HttpException;
use Amichiamoci\FsMicroservice\Storage;
use Amichiamoci\FsMicroservice\UploadRequest;

header('Cache-Control: no-store');
header('Content-Type: text/plain; charset=utf-8');

try {
    // The built-in server passes every request to this file, including requests for existing files.
    if (explode('?', $_SERVER['REQUEST_URI'], 2)[0] !== '/store') {
        throw new HttpException(404, 'Risorsa non trovata.');
    }
    if ($_SERVER['REQUEST_METHOD'] !== 'POST') {
        header('Allow: POST');
        throw new HttpException(405, 'Usa il metodo POST.');
    }

    // PHP discards the whole form when it exceeds this limit.
    if ((int) ($_SERVER['CONTENT_LENGTH'] ?? 0) > ini_parse_quantity(ini_get('post_max_size'))) {
        throw new HttpException(413, 'La richiesta supera la dimensione massima.');
    }

    $request = UploadRequest::fromForm($_POST, $_FILES);
    $document = new DocumentBuilder()->build($request->files, $request->extension());
    $uri = new Storage()->save($request->name, $document, $request->roots);

    http_response_code(201);
    echo $uri;
} catch (HttpException $error) {
    http_response_code($error->status);
    echo $error->getMessage();
}
