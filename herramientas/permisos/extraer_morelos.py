"""Convierte el papel de trabajo MORELOS_tramites_estatales_municipales_2026.xlsx en el catálogo de permisos de la
plataforma (AuxiliarContable.Application/Permisos/permisos_morelos.json). Sin IA: solo copia lo que ya está en el libro.

Uso: python -I herramientas/permisos/extraer_morelos.py RUTA_DEL_XLSX SALIDA_JSON
"""
import json
import sys

import openpyxl


def txt(v, n=220):
    s = '' if v is None else str(v).strip()
    return s if len(s) <= n else s[:n - 1] + '…'


def num(v):
    try:
        return round(float(v), 2)
    except (TypeError, ValueError):
        return None


def main(xlsx, salida):
    wb = openpyxl.load_workbook(xlsx, read_only=True, data_only=True)
    indice = list(wb['ÍNDICE'].iter_rows(values_only=True))
    uma = next(num(r[2]) for r in indice if r and r[0] and str(r[0]).startswith('Valor UMA'))

    giros, por_nombre = [], {}
    for r in list(wb['GIROS'].iter_rows(values_only=True))[1:]:
        if not r[0]:
            continue
        giros.append({'c': r[0], 'n': txt(r[1], 120), 'alcohol': r[3] or 'no', 're': r[4] or '', 'aparte': txt(r[6], 120)})
        por_nombre[str(r[1]).strip()] = r[0]

    estatal = []
    for r in list(wb['ESTATAL'].iter_rows(values_only=True))[1:]:
        if not r[0]:
            continue
        texto = str(r[8] or '').strip()
        # Los nombres de giro llevan comas («Vinatería, depósito o venta…»): se busca cada nombre completo en el texto.
        claves = ['*'] if texto == 'Todos' else sorted({c for n, c in por_nombre.items() if n in texto})
        estatal.append({'c': r[0], 'tema': txt(r[1], 60), 'obligacion': txt(r[2], 300), 'quien': txt(r[3], 300),
                        'fundamento': txt(r[4], 300), 'cuota': txt(r[5], 300), 'periodicidad': txt(r[6], 160),
                        'autoridad': txt(r[7], 160), 'giros': claves})

    municipios = []
    for ws in wb.worksheets:
        if not ws.title[:3].isdigit():
            continue
        filas = ws.iter_rows(values_only=True)
        titulo = str(next(filas)[0])
        h = next(filas)
        col = {nombre: i for i, nombre in enumerate(h)}
        inegi = titulo.split('INEGI ')[1].split(')')[0]
        nombre = titulo.split(' (INEGI')[0]
        por_giro = {}
        for r in filas:
            giro = por_nombre.get(str(r[col['Giro regulatorio']] or '').strip())
            if not giro or giro in por_giro:
                continue

            def c(k, n=220):
                return txt(r[col[k]], n)

            por_giro[giro] = {
                'funcionamiento': {'concepto': c('FUNCIONAMIENTO sin alcohol · concepto'), 'uma': num(r[col['Funcionamiento UMA']])},
                'pc': {'concepto': c('PROTECCIÓN CIVIL · concepto'), 'min': num(r[col['PC UMA mín']]), 'max': num(r[col['PC UMA máx']]),
                       'fundamento': c('PC · fundamento')},
                'ambiental': {'concepto': c('AMBIENTAL / ECOLOGÍA · concepto'), 'min': num(r[col['Ambiental UMA mín']]),
                              'max': num(r[col['Ambiental UMA máx']]), 'fundamento': c('Ambiental · fundamento')},
                'suelo': {'concepto': c('USO DE SUELO · concepto'), 'uma': num(r[col['Uso de suelo UMA']]), 'fundamento': c('Uso de suelo · fundamento')},
                'sanitario': {'concepto': c('SANITARIO MUNICIPAL · concepto'), 'uma': num(r[col['Sanitario UMA']]), 'fundamento': c('Sanitario · fundamento')},
                'alcohol': {'concepto': c('LICENCIA ALCOHOL · concepto de la ley'), 'nuevaMin': num(r[col['Alcohol nueva UMA mín']]),
                            'nuevaMax': num(r[col['Alcohol nueva UMA máx']]), 'refrendoMin': num(r[col['Alcohol refrendo UMA mín']]),
                            'refrendoMax': num(r[col['Alcohol refrendo UMA máx']]), 'fundamento': c('Alcohol · fundamento')},
                'aperturaSin': num(r[col['APERTURA sin alcohol · UMA (mínimos fijos)']]),
                'aperturaCon': num(r[col['APERTURA con alcohol · UMA']]),
                'impactoAmbiental': c('IMPACTO AMBIENTAL ESTATAL · cuándo se requiere (REIA art. 17)', 300),
            }
        municipios.append({'inegi': inegi, 'nombre': nombre, 'giros': por_giro})

    datos = {'fuente': 'Leyes de Ingresos 2026 de los 36 municipios de Morelos y leyes estatales (Consejería Jurídica); papel de trabajo del 04-11-2026',
             'uma': uma, 'giros': giros, 'estatal': estatal, 'municipios': municipios}
    with open(salida, 'w', encoding='utf-8') as f:
        json.dump(datos, f, ensure_ascii=False, separators=(',', ':'))
    print(len(giros), 'giros,', len(estatal), 'estatales,', len(municipios), 'municipios')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
