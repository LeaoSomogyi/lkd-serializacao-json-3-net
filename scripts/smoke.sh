#!/usr/bin/env bash
# Smoke test do contrato HTTP — IDÊNTICO nos repos -java e -net.
# Uso: BASE_URL=http://localhost:8081 ./scripts/smoke.sh
set -euo pipefail
BASE_URL="${BASE_URL:-http://localhost:8080}"
API_KEY="${API_KEY:-lkd-demo-key}"
fail() { echo "❌ $1"; exit 1; }
ok()   { echo "✅ $1"; }

echo "Aguardando $BASE_URL/health ..."
for i in $(seq 1 60); do
  if curl -fsS "$BASE_URL/health" >/dev/null 2>&1; then break; fi
  sleep 2
  [ "$i" = 60 ] && fail "app não respondeu /health em 120s"
done
ok "/health ($(curl -fsS "$BASE_URL/health" | jq -r .stack))"

hdr=$(mktemp); body=$(mktemp)
ct='Content-Type: application/json'

# --- Peça 1: defaults e configuração global (showcase determinístico) ----------
expected='{"id":"665f1c2e8a1b2c3d4e5f6a7b","name":"Teclado mecânico","sku":"KB-001","price":199.90,"availability":"LOW_STOCK","createdAt":"2026-12-11T12:00:00.123Z","releaseDate":"2026-12-11","tags":["periférico","usb-c"],"dimensions":{"widthCm":44.5,"heightCm":3.8,"depthCm":13.2},"attributes":{"layout":"ABNT2","switch":"brown"},"shipping":[{"type":"express","days":1,"fee":29.90},{"type":"pickup","storeCode":"SP-01"}],"supplier":{"name":"ACME Periféricos Ltda","country":"BR"}}'
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -H 'X-Correlation-Id: smoke-123' "$BASE_URL/api/json/showcase")
[ "$code" = 200 ] || fail "showcase devolveu $code"
grep -qi '^content-type: application/json' "$hdr" || fail "showcase sem Content-Type application/json"
grep -qi '^x-correlation-id: smoke-123' "$hdr" || fail "correlation id não voltou no header"
jq -e --argjson exp "$expected" '. == $exp' "$body" >/dev/null || fail "showcase diferente do contrato: $(cat "$body")"
grep -q '"name":"Teclado mecânico"' "$body" || fail "acentos escapados no showcase: $(cat "$body")"
grep -q '"availability":"LOW_STOCK"' "$body" || fail "enum não saiu como string: $(cat "$body")"
grep -q 'discountPrice' "$body" && fail "campo null não foi omitido (discountPrice): $(cat "$body")"
grep -q 'legalName\|internalCode' "$body" && fail "mix-in não aplicado no supplier: $(cat "$body")"
grep -q '{"type":"express"' "$body" || fail "discriminador não é a primeira propriedade: $(cat "$body")"
ok "showcase igual ao contrato (acentos, enum, null omitido, datas, mix-in, polimorfismo)"

# --- Peça 2: polimorfismo ----------------------------------------------------------
quote() { curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -d "$1" "$BASE_URL/api/json/shipping/quote"; }
code=$(quote '{"type":"express","days":1,"fee":29.90}')
[ "$code" = 200 ] || fail "quote express devolveu $code: $(cat "$body")"
jq -e '.option.type == "express" and .summary == "express: 1 dia(s), frete 29.90"' "$body" >/dev/null || fail "quote express inesperado: $(cat "$body")"
ok "quote express -> $(jq -c . "$body")"

code=$(quote '{"days":2,"fee":19.9,"type":"express"}')
[ "$code" = 200 ] || fail "quote com discriminador fora de ordem devolveu $code: $(cat "$body")"
jq -e '.summary == "express: 2 dia(s), frete 19.90"' "$body" >/dev/null || fail "quote fora de ordem inesperado: $(cat "$body")"
grep -q '"option":{"type":"express"' "$body" || fail "discriminador não saiu primeiro na resposta: $(cat "$body")"
ok "discriminador fora de ordem aceito"

code=$(quote '{"type":"pickup","storeCode":"SP-01"}')
[ "$code" = 200 ] || fail "quote pickup devolveu $code: $(cat "$body")"
jq -e '.option.type == "pickup" and .summary == "pickup: loja SP-01"' "$body" >/dev/null || fail "quote pickup inesperado: $(cat "$body")"
ok "quote pickup"

code=$(quote '{"type":"drone","days":1}')
[ "$code" = 400 ] || fail "tipo desconhecido devolveu $code (esperado 400): $(cat "$body")"
jq -e '.title == "Invalid JSON" and .reason == "unknown-type" and (.correlationId | length > 0)' "$body" >/dev/null || fail "400 de tipo desconhecido inesperado: $(cat "$body")"
ok "tipo desconhecido -> 400 unknown-type"

# --- CRUD + API key + validação ------------------------------------------------------
payload='{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -d "$payload" "$BASE_URL/api/products")
[ "$code" = 401 ] || fail "POST sem api key devolveu $code (esperado 401)"
ok "POST sem api key -> 401"

code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d '{"name":"","sku":"","price":0,"stock":-1}' "$BASE_URL/api/products")
[ "$code" = 400 ] || fail "POST inválido devolveu $code (esperado 400)"
jq -e '.errors.name and .errors.price and .errors.stock' "$body" >/dev/null || fail "400 sem errors camelCase: $(cat "$body")"
ok "POST inválido -> 400 com errors"

# --- Peça 3: entrada estrita ---------------------------------------------------------
post() { curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d "$1" "$BASE_URL/api/products"; }
code=$(post '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"color":"preto"}')
[ "$code" = 400 ] || fail "propriedade desconhecida devolveu $code (esperado 400): $(cat "$body")"
jq -e '.title == "Invalid JSON" and .reason == "unknown-property" and (.correlationId | length > 0)' "$body" >/dev/null || fail "400 de propriedade desconhecida inesperado: $(cat "$body")"
ok "propriedade desconhecida -> 400 unknown-property"

code=$(post '{"name":"Teclado","name":"Mouse","sku":"KB-001","price":199.90,"stock":10}')
[ "$code" = 400 ] || fail "propriedade duplicada devolveu $code (esperado 400): $(cat "$body")"
jq -e '.title == "Invalid JSON" and .reason == "duplicate-property"' "$body" >/dev/null || fail "400 de propriedade duplicada inesperado: $(cat "$body")"
ok "propriedade duplicada -> 400 duplicate-property"

code=$(post '{"name":')
[ "$code" = 400 ] || fail "JSON quebrado devolveu $code (esperado 400): $(cat "$body")"
jq -e '.title == "Invalid JSON" and .reason == "malformed"' "$body" >/dev/null || fail "400 de JSON quebrado inesperado: $(cat "$body")"
ok "JSON quebrado -> 400 malformed"

code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d "$payload" "$BASE_URL/api/products")
[ "$code" = 201 ] || fail "POST válido devolveu $code: $(cat "$body")"
grep -qi '^location:' "$hdr" || fail "201 sem header Location"
id=$(jq -r .id "$body")
ok "POST -> 201 (id $id)"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id")
[ "$code" = 200 ] || fail "GET por id devolveu $code"
jq -e '.name == "Teclado" and .stock == 10 and (.createdAt | endswith("Z"))' "$body" >/dev/null || fail "GET com formato inesperado: $(cat "$body")"
grep -q '"price":199.90' "$body" || fail "escala do decimal perdida (esperado 199.90): $(cat "$body")"
ok "GET por id -> 200 (price 199.90 com a escala preservada)"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/000000000000000000000000")
[ "$code" = 404 ] || fail "GET inexistente devolveu $code"
jq -e '.status == 404 and (.correlationId | length > 0)' "$body" >/dev/null || fail "404 não é ProblemDetails: $(cat "$body")"
ok "GET inexistente -> 404"

# --- Peça 4: JSON Views ----------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/summary?limit=1000")
[ "$code" = 200 ] || fail "summary devolveu $code"
jq -e --arg id "$id" '[.[] | select(.id == $id)] | length == 1' "$body" >/dev/null || fail "summary sem o produto criado: $(cat "$body")"
jq -e 'all(.[]; keys == ["id","name","price"])' "$body" >/dev/null || fail "summary com campos fora da view: $(cat "$body")"
ok "summary (view) -> só id, name, price"

# --- Peça 5: streaming -------------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/stream?limit=1000")
[ "$code" = 200 ] || fail "stream devolveu $code"
jq -e --arg id "$id" '[.[] | select(.id == $id and .stock == 10 and .sku == "KB-001")] | length == 1' "$body" >/dev/null || fail "stream sem o produto completo: $(cat "$body")"
jq -e 'all(.[]; keys == ["createdAt","id","name","price","sku","stock"])' "$body" >/dev/null || fail "stream com formato inesperado: $(cat "$body")"
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/stream?limit=1")
[ "$code" = 200 ] || fail "stream?limit=1 devolveu $code"
jq -e 'length == 1' "$body" >/dev/null || fail "stream ignorou o limit: $(cat "$body")"
ok "stream -> array completo, limit respeitado"

code=$(curl -s -o /dev/null -w '%{http_code}' -X DELETE -H "X-Api-Key: $API_KEY" "$BASE_URL/api/products/$id")
[ "$code" = 204 ] || fail "DELETE devolveu $code"
ok "DELETE -> 204"

# Deixa um produto gravado para o CI mostrar o documento real no Mongo
code=$(post '{"name":"Teclado mecânico","sku":"KB-KEEP","price":199.90,"stock":10}')
[ "$code" = 201 ] || fail "POST do produto mantido devolveu $code: $(cat "$body")"
ok "produto KB-KEEP mantido para inspeção"

# --- Swagger ----------------------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/openapi/v1.json")
[ "$code" = 200 ] || fail "openapi devolveu $code"
jq -e '.paths["/api/products"] and .paths["/api/json/shipping/quote"] and .components.securitySchemes.ApiKey' "$body" >/dev/null || fail "openapi sem as rotas ou sem esquema ApiKey"
ok "openapi"

code=$(curl -s -L -o /dev/null -w '%{http_code}' "$BASE_URL/swagger")
[ "$code" = 200 ] || fail "swagger ui devolveu $code"
ok "swagger ui"

echo "🎉 smoke test OK em $BASE_URL"
