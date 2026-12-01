# Módulo Depositos — Especificación

## Propósito
Analiza referencias bancarias en formato 5+5 (10 dígitos totales):
- Primeros 5 → código numérico del alumno (`cuenta_a` o prefijo de matrícula)
- Últimos 5 → código del concepto de cobro (sufijo o contenido de `Clave`)

Detecta si la referencia ya fue utilizada en recibos previos para prevenir duplicados.

## Endpoints

| Método | Ruta | Alias legacy | Descripción |
|--------|------|--------------|-------------|
| GET | `/api/depositos/referencias/desglosar` | `/api/caja/referencias/desglosar` | Analiza referencia bancaria 5+5 |

## Parámetro de Entrada
| Parámetro | Tipo | Requerido | Descripción |
|-----------|------|-----------|-------------|
| `referencia` | `string` (query) | Sí | Referencia bancaria de 10 dígitos |

## Respuesta Exitosa (200 OK)
```json
{
  "referenciaOriginal": "2305012345",
  "codigoEstudiante5": "23050",
  "codigoConcepto5": "12345",
  "alumnoDetectado": {
    "matricula": "23050243",
    "nombreCompleto": "ORTEGON HERNANDEZ KLEBER",
    "carrera": "Ing. Industrial",
    "semestre": 4,
    "cuentaA": 23050
  },
  "conceptoDetectado": {
    "clave": "INSC-VIG",
    "descripcion": "Pago de Inscripción (Periodo Vigente 2026)",
    "cuotaBase": 2600.00
  },
  "recibosPrevios": [],
  "referenciaDuplicada": false,
  "mensaje": "Referencia 5+5 identificada exitosamente para ORTEGON HERNANDEZ KLEBER."
}
```

## Datos para Probar

### Referencia con alumno y concepto detectados
```
GET /api/depositos/referencias/desglosar?referencia=2305012345
```
- Alumno por `CuentaA = 23050` → ORTEGON HERNANDEZ KLEBER
- Concepto que termina en `12345`

### Referencia vacía (error controlado)
```
GET /api/depositos/referencias/desglosar?referencia=
→ { "mensaje": "Referencia vacía." }
```

### Referencia duplicada (ya usada en recibo)
```
GET /api/depositos/referencias/desglosar?referencia=<referencia_de_recibo_existente>
→ { "referenciaDuplicada": true, "mensaje": "Atención: Esta referencia bancaria ya tiene 1 recibo(s)..." }
```

## Lógica de Desacoplo
Este módulo extrae la lógica de `CajaService.DesglosarReferenciaAsync()` para mantener
separación de responsabilidades. CajaController ahora delega al alias `/api/caja/referencias/desglosar`
que responde desde este módulo.
