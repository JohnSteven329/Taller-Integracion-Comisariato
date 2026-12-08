#!/usr/bin/env bash
# Ejecuta los escenarios HTTP de la auditoría .NET y guarda código + cuerpo.
# Uso: BASE=http://127.0.0.1:5080 ./pruebas_http.sh <carpeta-salida>
set -u

BASE="${BASE:-http://127.0.0.1:5080}"
OUT="${1:?Uso: pruebas_http.sh <carpeta-salida>}"
mkdir -p "$OUT/body"
: > "$OUT/resumen-http.txt"
FACT_A="AUD-A-$(date +%s)"
FACT_B="AUD-B-$(date +%s)"
FACT_TRIG="AUD-T-$(date +%s)"

req() {
  local nombre="$1" metodo="$2" ruta="$3" datos="${4:-}"
  local archivo="$OUT/body/$nombre.json"
  local code
  if [ -n "$datos" ]; then
    code=$(curl -sS -o "$archivo" -w '%{http_code}' -X "$metodo" \
      -H 'Content-Type: application/json' -d "$datos" "$BASE$ruta")
  else
    code=$(curl -sS -o "$archivo" -w '%{http_code}' -X "$metodo" "$BASE$ruta")
  fi
  printf '%-14s %-6s %-46s -> %s\n' "$nombre" "$metodo" "$ruta" "$code" | tee -a "$OUT/resumen-http.txt"
  LAST_CODE="$code"
  LAST_BODY="$archivo"
}

echo "== Pruebas HTTP de auditoría .NET ==" | tee -a "$OUT/resumen-http.txt"
echo "Base: $BASE" | tee -a "$OUT/resumen-http.txt"
echo "Facturas: $FACT_A / $FACT_B" | tee -a "$OUT/resumen-http.txt"
echo | tee -a "$OUT/resumen-http.txt"

# G4 / salud y documentación
req g4-health GET /health
req c10-swagger-ui GET /swagger/index.html
req c10-swagger-json GET /swagger/v1/swagger.json
jq -r '.paths | keys[]' "$OUT/body/c10-swagger-json.json" > "$OUT/swagger-paths.txt" 2>/dev/null

# C1: venta exitosa
req c1-venta-201 POST /api/ventas \
  "{\"numeroFactura\":\"$FACT_A\",\"clienteId\":1,\"empleadoId\":1,\"formaPago\":\"Efectivo\",\"productoId\":2,\"cantidad\":2}"
VENTA_A=$(jq -r '.ventaId // empty' "$OUT/body/c1-venta-201.json" 2>/dev/null)

# C2: falta campo obligatorio (cantidad)
req c2-sin-cantidad-400 POST /api/ventas \
  "{\"numeroFactura\":\"$FACT_A-X\",\"clienteId\":1,\"empleadoId\":1,\"formaPago\":\"Efectivo\",\"productoId\":2}"

# C3: factura duplicada
req c3-duplicada-409 POST /api/ventas \
  "{\"numeroFactura\":\"$FACT_A\",\"clienteId\":1,\"empleadoId\":1,\"formaPago\":\"Efectivo\",\"productoId\":2,\"cantidad\":1}"

# C4: stock insuficiente
req c4-stock-422 POST /api/ventas \
  "{\"numeroFactura\":\"$FACT_A-S\",\"clienteId\":1,\"empleadoId\":1,\"formaPago\":\"Efectivo\",\"productoId\":2,\"cantidad\":99999}"

# C5: anular 200 / 404 / 409
req c5-anular-200 POST "/api/ventas/$VENTA_A/anular"
req c5-anular-404 POST "/api/ventas/999999/anular"
req c5-anular-409 POST "/api/ventas/$VENTA_A/anular"

# C7: ventas por empleado 200 / 404
req c7-empleado-200 GET /api/empleados/1/ventas
req c7-empleado-404 GET /api/empleados/999999/ventas

# C8: movimientos
req c8-movimientos-200 GET /api/productos/1/movimientos

# C6: stock bajo (vacío y luego con un producto bajo el mínimo)
req c6-stock-bajo-200 GET /api/productos/stock-bajo

req c6b-venta-baja-stock-201 POST /api/ventas \
  "{\"numeroFactura\":\"$FACT_B\",\"clienteId\":1,\"empleadoId\":1,\"formaPago\":\"Efectivo\",\"productoId\":1,\"cantidad\":80}"
VENTA_B=$(jq -r '.ventaId // empty' "$OUT/body/c6b-venta-baja-stock-201.json" 2>/dev/null)

req c6c-stock-bajo-con-datos-200 GET /api/productos/stock-bajo
req c6d-anular-venta-baja-200 POST "/api/ventas/$VENTA_B/anular"

echo
echo "Venta C1 ID=$VENTA_A  Venta C6 ID=$VENTA_B" | tee -a "$OUT/resumen-http.txt"
