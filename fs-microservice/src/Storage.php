<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

use Google\Client;
use Google\Service\Drive;
use GuzzleHttp\Client as HttpClient;
use Richie314\SimpleVirtualFS\VirtualFilesystem;
use RuntimeException;
use Throwable;

/** Writes documents to the local volume or to the encrypted Google Drive folder shared with the Staff Panel. */
final readonly class Storage
{
    public function __construct(private string $localDirectory = '/data/files')
    {
    }

    /**
     * Tries each archive once, in order, and returns the URI of the stored document.
     *
     * @param string $name Relative destination path, which VirtualFS validates.
     * @param non-empty-list<StorageRoot> $roots
     * @throws HttpException If no archive accepted the document.
     */
    public function save(string $name, string $document, array $roots): string
    {
        foreach ($roots as $root) {
            $uri = $root->value . $name;
            try {
                $this->mount($root)->write($uri, $document);
                return $uri;
            } catch (Throwable $error) {
                // The message can contain private paths or credentials, so log only the kind of failure.
                error_log(sprintf('Storage in %s failed: %s (code %s).', $root->name, $error::class, $error->getCode()));
            }
        }
        throw new HttpException(503, 'Salvataggio non riuscito negli archivi indicati.');
    }

    /** Mounts only the archive being tried, so that local uploads work without Drive credentials. */
    private function mount(StorageRoot $root): VirtualFilesystem
    {
        $filesystem = new VirtualFilesystem();
        match ($root) {
            StorageRoot::Local => $filesystem->mountLocal('app', $this->localDirectory),
            StorageRoot::Drive => $this->mountDrive($filesystem),
        };
        return $filesystem;
    }

    private function mountDrive(VirtualFilesystem $filesystem): void
    {
        // The Staff Panel reads the same variables, and must find the documents in the same folder with the same key.
        $folder = getenv('VFS_DRIVE_FOLDER');
        $key = base64_decode(getenv('VFS_DRIVE_BASE_KEY') ?: '', true);
        $clientId = getenv('VFS_DRIVE_CLIENT_ID');
        $secret = getenv('VFS_DRIVE_CLIENT_SECRET');
        $token = getenv('VFS_DRIVE_REFRESH_TOKEN');
        if (!$folder || !$clientId || !$secret || !$token || $key === false || strlen($key) !== 32) {
            throw new RuntimeException('Incomplete encrypted Drive configuration.');
        }

        $client = new Client();
        $client->setClientId($clientId);
        $client->setClientSecret($secret);
        $client->setAccessToken(['access_token' => '', 'refresh_token' => $token]);
        $client->setHttpClient(new HttpClient(['timeout' => 5, 'connect_timeout' => 3]));
        // Clean names like the Staff Panel does, so that both resolve the same paths.
        $filesystem->mountGoogleDrive('drive', new Drive($client), $folder, ['sanitize_chars' => '/'], $key);
    }
}
