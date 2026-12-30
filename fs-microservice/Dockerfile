FROM composer:2 AS composer
FROM php:8.5-fpm-alpine

# GD and EXIF prepare the images, and qpdf prepares the PDFs to merge.
RUN apk add --no-cache libjpeg-turbo libpng libwebp qpdf unzip \
    && apk add --no-cache --virtual .gd-build-deps libjpeg-turbo-dev libpng-dev libwebp-dev \
    && docker-php-ext-configure gd --with-jpeg --with-webp \
    && docker-php-ext-install -j"$(nproc)" exif gd \
    && apk del .gd-build-deps

WORKDIR /var/www/html
COPY --from=composer /usr/bin/composer /usr/local/bin/composer
COPY composer.json composer.lock ./
RUN composer install --no-dev --no-interaction --prefer-dist --no-autoloader

COPY config/uploads.ini /usr/local/etc/php/conf.d/uploads.ini
COPY --chmod=755 config/ready.sh /usr/local/bin/upload-ready
COPY public public
COPY src src
COPY tests tests
RUN composer dump-autoload --no-dev --classmap-authoritative

# User ID 33 already owns the files in existing upload volumes.
RUN adduser -D -H -u 33 amichiamoci \
    && install -d -m 0700 -o amichiamoci -g amichiamoci /data/files
VOLUME [ "/data/files" ]

# Docker lets unprivileged users open port 80.
USER amichiamoci
EXPOSE 80
STOPSIGNAL SIGTERM
HEALTHCHECK --interval=10s --timeout=3s CMD ["/usr/local/bin/upload-ready"]
CMD ["php", "-S", "0.0.0.0:80", "-t", "public", "public/index.php"]
