<?php

declare(strict_types=1);

namespace Amichiamoci\FsMicroservice;

/** The archives where a document can be stored, each with the root of its URIs. */
enum StorageRoot: string
{
    case Local = 'app:///';
    case Drive = 'drive:///';
}
