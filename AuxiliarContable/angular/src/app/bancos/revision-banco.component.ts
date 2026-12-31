import { CurrencyPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { cuadrar, describirCambio } from './cuadre';
import {
  CLASES, ClaseDeBanco, DatosDeLaCuenta, MovimientoRevisadoDto, RevisionBancoService, RevisionDeBancoDto, TIPOS_DE_CUENTA, tituloDeClase,
} from './revision-banco.service';

type Confirmacion =
  | { tipo: 'movimiento'; indice: number; nuevo: MovimientoRevisadoDto; cambios: string[] }
  | { tipo: 'borrar'; indice: number; cambios: string[] }
  | { tipo: 'cuenta'; nueva: DatosDeLaCuenta; cambios: string[] };

/**
 * Bancos (Excel «Para claudio», hoja Información): «esto parece un estado de cuenta, ¿es correcto?», lo que se leyó en
 * el orden del banco (fecha, concepto e importe), corregir con «¿está seguro?» (las sumas cambian solas) y, al final,
 * «esta información ya está correcta» y «¿subirás algo más?».
 */
@Component({
  selector: 'app-revision-banco',
  imports: [FormsModule, CurrencyPipe, RouterLink, NgTemplateOutlet],
  templateUrl: './revision-banco.component.html',
  styleUrl: './revision-banco.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RevisionBancoComponent implements OnInit {
  private readonly api = inject(RevisionBancoService);
  private readonly ruta = inject(ActivatedRoute);

  readonly clases = CLASES;
  readonly tiposDeCuenta = TIPOS_DE_CUENTA;
  readonly titulo = tituloDeClase;

  readonly clienteId = signal<string | null>(null);
  readonly documentoId = signal<string | null>(null);
  readonly datos = signal<RevisionDeBancoDto | null>(null);
  readonly cuenta = signal<DatosDeLaCuenta | null>(null);
  readonly movimientos = signal<MovimientoRevisadoDto[]>([]);
  readonly paso = signal<'clase' | 'elegir' | 'revisar' | 'listo'>('clase');
  readonly cargando = signal(true);
  readonly ocupado = signal(false);
  readonly error = signal<string | null>(null);

  /** El renglón que se está corrigiendo (-1 = uno nuevo) y su borrador. */
  readonly editando = signal<number | null>(null);
  borrador: MovimientoRevisadoDto = { concepto: '', naturaleza: 'cargo', importe: 0, editado: false };
  readonly editandoCuenta = signal(false);
  borradorCuenta: DatosDeLaCuenta = { clase: 'estado_de_cuenta' };
  readonly confirmacion = signal<Confirmacion | null>(null);

  readonly cuadre = computed(() => {
    const c = this.cuenta();
    return cuadrar(this.movimientos(), c?.saldoInicial, c?.saldoFinal, c?.tipoDeCuenta);
  });

  readonly esTransferencia = computed(() => this.cuenta()?.clase === 'transferencia');
  readonly corregidos = computed(() => this.movimientos().filter(m => m.editado).length);

  ngOnInit(): void {
    this.clienteId.set(this.ruta.snapshot.queryParamMap.get('cliente'));
    this.documentoId.set(this.ruta.snapshot.paramMap.get('documentoId'));
    this.cargar();
  }

  private cargar(): void {
    const org = this.clienteId();
    const doc = this.documentoId();
    if (!org || !doc) {
      this.error.set('Falta el archivo que quieres revisar.');
      this.cargando.set(false);
      return;
    }
    this.cargando.set(true);
    this.api.revision(org, doc).subscribe({
      next: r => {
        this.datos.set(r);
        this.cuenta.set(this.copiarCuenta(r));
        this.movimientos.set(r.movimientos);
        this.paso.set(r.confirmada ? 'listo' : r.revisado ? 'revisar' : 'clase');
        this.cargando.set(false);
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo leer el archivo.'));
        this.cargando.set(false);
      },
    });
  }

  /** «¿Es correcto?» */
  esCorrecto(): void {
    this.paso.set('revisar');
    this.guardar(false);
  }

  elegirClase(clase: ClaseDeBanco): void {
    this.cuenta.update(c => (c ? { ...c, clase } : c));
    this.paso.set('revisar');
    this.guardar(false);
  }

  // ---- Movimientos ----

  editar(i: number): void {
    this.borrador = { ...this.movimientos()[i] };
    this.editando.set(i);
    this.confirmacion.set(null);
  }

  agregar(): void {
    this.borrador = { fecha: this.cuenta()?.periodoFinal ?? '', concepto: '', naturaleza: 'cargo', importe: 0, editado: true };
    this.editando.set(-1);
    this.confirmacion.set(null);
  }

  cancelarEdicion(): void {
    this.editando.set(null);
    this.confirmacion.set(null);
  }

  /** Antes de cambiar, «¿está seguro?» con lo que cambia. */
  pedirConfirmacion(): void {
    const i = this.editando();
    if (i === null) return;
    const nuevo: MovimientoRevisadoDto = { ...this.borrador, concepto: this.borrador.concepto.trim(), importe: Math.abs(Number(this.borrador.importe) || 0) };
    if (i === -1) {
      this.confirmacion.set({ tipo: 'movimiento', indice: -1, nuevo, cambios: [`Agregar: ${nuevo.fecha || 'sin fecha'} · ${nuevo.concepto || 'sin concepto'} · ${nuevo.naturaleza === 'abono' ? 'entrada' : 'salida'} de ${nuevo.importe.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' })}`] });
      return;
    }
    const antes = this.movimientos()[i];
    const cambios = describirCambio(antes, nuevo);
    if (!cambios.length) {
      this.cancelarEdicion();
      return;
    }
    this.confirmacion.set({ tipo: 'movimiento', indice: i, nuevo, cambios });
  }

  pedirBorrar(i: number): void {
    const m = this.movimientos()[i];
    this.editando.set(null);
    this.confirmacion.set({ tipo: 'borrar', indice: i, cambios: [`Quitar: ${m.fecha || 'sin fecha'} · ${m.concepto} · ${m.importe.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' })}`] });
  }

  // ---- Datos de la cuenta ----

  editarCuenta(): void {
    this.borradorCuenta = { ...(this.cuenta() as DatosDeLaCuenta) };
    this.editandoCuenta.set(true);
    this.confirmacion.set(null);
  }

  pedirConfirmacionDeCuenta(): void {
    const antes = this.cuenta() as DatosDeLaCuenta;
    const nueva = { ...this.borradorCuenta, terminacion: this.borradorCuenta.terminacion?.trim() || null, banco: this.borradorCuenta.banco?.trim() || null };
    const etiquetas: [keyof DatosDeLaCuenta, string][] = [
      ['banco', 'Banco'], ['terminacion', 'Terminación'], ['tipoDeCuenta', 'Tipo de cuenta'], ['periodoInicial', 'Del'], ['periodoFinal', 'Al'],
      ['saldoInicial', 'Saldo inicial'], ['saldoFinal', 'Saldo final'], ['intereses', 'Intereses'], ['pagoParaNoGenerarIntereses', 'Pago para no generar intereses'],
    ];
    const cambios = etiquetas
      .filter(([k]) => (antes[k] ?? null) !== (nueva[k] ?? null) && String(antes[k] ?? '') !== String(nueva[k] ?? ''))
      .map(([k, t]) => `${t}: ${antes[k] ?? '—'} → ${nueva[k] ?? '—'}`);
    if (!cambios.length) {
      this.editandoCuenta.set(false);
      return;
    }
    this.confirmacion.set({ tipo: 'cuenta', nueva, cambios });
  }

  // ---- «¿Está seguro?» ----

  siEstoySeguro(): void {
    const c = this.confirmacion();
    if (!c) return;
    if (c.tipo === 'cuenta') {
      this.cuenta.set(c.nueva);
      this.editandoCuenta.set(false);
    } else if (c.tipo === 'borrar') {
      this.movimientos.update(l => l.filter((_, j) => j !== c.indice));
    } else if (c.indice === -1) {
      this.movimientos.update(l => [...l, { ...c.nuevo, editado: true, antes: 'agregado a mano' }]);
    } else {
      this.movimientos.update(l => l.map((m, j) => (j === c.indice
        ? { ...c.nuevo, editado: true, antes: m.editado ? m.antes : c.cambios.join('; ') }
        : m)));
    }
    this.confirmacion.set(null);
    this.editando.set(null);
    this.guardar(false);
  }

  noEstoySeguro(): void {
    this.confirmacion.set(null);
  }

  /** «Esta información ya está correcta». */
  yaEstaCorrecta(): void {
    this.guardar(true);
  }

  volverARevisar(): void {
    this.paso.set('revisar');
  }

  private guardar(confirmar: boolean): void {
    const org = this.clienteId();
    const doc = this.documentoId();
    const cuenta = this.cuenta();
    if (!org || !doc || !cuenta || !this.datos()?.puedeEditar) return;
    this.ocupado.set(true);
    this.error.set(null);
    this.api.guardar(org, doc, { ...cuenta, movimientos: this.movimientos(), confirmar }).subscribe({
      next: r => {
        this.datos.update(d => (d ? { ...d, confirmada: r.confirmada, revisado: true, correcciones: r.correcciones } : d));
        if (confirmar) this.paso.set('listo');
        this.ocupado.set(false);
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
        this.ocupado.set(false);
      },
    });
  }

  private copiarCuenta(r: RevisionDeBancoDto): DatosDeLaCuenta {
    return {
      clase: r.clase, tipoDeCuenta: r.tipoDeCuenta, banco: r.banco, terminacion: r.terminacion, periodoInicial: r.periodoInicial,
      periodoFinal: r.periodoFinal, saldoInicial: r.saldoInicial, saldoFinal: r.saldoFinal, intereses: r.intereses,
      pagoParaNoGenerarIntereses: r.pagoParaNoGenerarIntereses, signo: r.signo,
    };
  }

  tipoDeCuenta(clave: string | null | undefined): string {
    return TIPOS_DE_CUENTA.find(t => t.clave === clave)?.titulo ?? 'sin decir';
  }
}
