<?php
declare(strict_types=1);

require dirname(__DIR__) . '/config.php';

$token = getenv('API_TOKEN');
if (!$token || !$connection) {
    exit(1);
}

if (($argv[1] ?? null) === '--initialize') {
    // The generator emits DROP TABLE statements. Never import over an existing schema.
    if (!$connection->query('SHOW TABLES')->num_rows) {
        $sql = tmpfile();
        $generator = proc_open(
            [PHP_BINARY, __DIR__ . '/mock-database.php', getenv('MYSQL_DATABASE')],
            [1 => $sql, 2 => ['file', '/dev/null', 'w']],
            $pipes
        );
        if (!$generator || proc_close($generator) !== 0) {
            throw new RuntimeException('Staff Panel mock generation failed.');
        }
        // MariaDB already created the configured database. Skip only CREATE DATABASE.
        rewind($sql);
        if (!str_starts_with(fgets($sql), 'CREATE DATABASE ')) {
            throw new RuntimeException('Unexpected Staff Panel fixture format.');
        }
        $import = proc_open(
            ['mariadb', '--host=' . getenv('MYSQL_HOST'), '--user=' . getenv('MYSQL_USER'), '--skip-ssl'],
            [0 => $sql, 2 => ['file', '/dev/null', 'w']],
            $pipes,
            env_vars: ['MYSQL_PWD' => getenv('MYSQL_PASSWORD')]
        );
        if (!$import || proc_close($import) !== 0) {
            throw new RuntimeException('Staff Panel mock import failed.');
        }
        fclose($sql);
        // The generator leaves out the coordinates. Keep a venue without them, because the app must handle both.
        $connection->query('UPDATE `field` SET `location` = POINT(10.31 + `id` / 100, 43.55) WHERE `id` < 3');
    }
    $connection->execute_query(
        "INSERT INTO api_token (name, `key`) VALUES ('Amichiamoci development', ?)
         ON DUPLICATE KEY UPDATE name = VALUES(name)",
        [$token]
    );
    $connection->commit();

    exit(0);
}
$context = stream_context_create(['http' => [
    'header' => "App-Bearer: $token",
    'timeout' => 3,
]]);
$result = @file_get_contents('http://127.0.0.1/api/edition', false, $context);
exit($result && isset(json_decode($result, true)['storage']) ? 0 : 1);
