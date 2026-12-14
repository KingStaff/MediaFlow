#!/usr/bin/env bash
# Run while local development writes are paused. Never replace the current database.
set -euo pipefail
cd "$(dirname "$0")/.."
umask 077
target="mf_check_$(date +%s)_$$"
dir=$(mktemp -d)
db() { docker compose exec -T db "$@"; }
db pg_dump -U postgres -Fc postgres > "$dir/db.dump"
tar czf "$dir/files.tar.gz" -C backend/src/MediaFlow.Api .private
db createdb -U postgres "$target"
trap 'db dropdb -U postgres "$target"; rm -rf -- "$dir"' EXIT
db pg_restore -U postgres -d "$target" --exit-on-error < "$dir/db.dump"
tar xzf "$dir/files.tar.gz" -C "$dir"
diff -qr backend/src/MediaFlow.Api/.private "$dir/.private"
for database in postgres "$target"; do
 db psql -U postgres -d "$database" -qAt -v ON_ERROR_STOP=1 -c 'SELECT "Id",md5("Data") FROM "Studios" ORDER BY 1' > "$dir/$database"
done
test -s "$dir/postgres"
cmp "$dir/postgres" "$dir/$target"
echo "Verified studio data and private files in isolated restore"
