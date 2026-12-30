<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

use RuntimeException;
use Throwable;

/** A failure to report to the caller, with a message in Italian that reveals no private detail. */
final class HttpException extends RuntimeException
{
    public function __construct(public readonly int $status, string $message, ?Throwable $previous = null)
    {
        parent::__construct($message, previous: $previous);
    }
}
