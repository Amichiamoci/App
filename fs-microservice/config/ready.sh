#!/bin/sh
# A method rejection checks the PHP upload router without writing a file or adding a health route.
status=$(curl --silent --output /dev/null --write-out '%{http_code}' http://127.0.0.1:8080/store)
[ "$status" = 405 ]
