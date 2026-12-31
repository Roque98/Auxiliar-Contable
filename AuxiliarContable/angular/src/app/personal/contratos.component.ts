import { CurrencyPipe, DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnChanges, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DocumentosService } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro, ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import { CLASES, COLUMNAS_DE_CONTRATOS, CONTRAPARTES, Marcados, Opcion, VIGENCIAS, buscarEnContrato, etiqueta, filtrar } from './filtros';
import { ContratoDto, ContratosDto, GuardarContratoDto, PersonalService } from './personal.service';

/**
 * «Mi negocio › Contratos»: los contratos del negocio clasificados por con quién (proveedor, cliente, acreedor, banco,
 * personal…) y de qué son (compraventa, servicios, arrendamiento…), con su vigencia y su archivo. Se ligan al ente por
 * su RFC o a un trabajador. Desde «Entes» se llega con el RFC ya filtrado.
 */
@Component({
  selector: 'app-contratos',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe, NgTemplateOutlet, BarraDeFiltrosComponent],
  templateUrl: './contratos.component.html',
  styleUrls: ['./tabla.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContratosComponent implements OnChanges {
  private readonly api = inject(PersonalService);
  private readonly documentos = inject(DocumentosService);

  readonly organizacionId = input.required<string>();
  /** Viene de «Entes»: solo los contratos de ese RFC (se puede quitar). */
  readonly rfc = input<string | null>(null);

  readonly contrapartes = CONTRAPARTES;
  readonly clases = CLASES;
  readonly datos = signal<ContratosDto | null>(null);
  readonly error = signal<string | null>(null);
  readonly marcados = signal<Marcados>({ contraparte: [], clase: [], vigencia: [], rfc: [] });
  readonly texto = signal('');
  readonly abierto = signal<string | null>(null);
  readonly borrador = signal<GuardarContratoDto | null>(null);
  readonly guardando = signal(false);
  readonly subiendo = signal(false);

  readonly visibles = computed(() => filtrar(this.datos()?.contratos ?? [], this.marcados(), COLUMNAS_DE_CONTRATOS, this.texto(), buscarEnContrato));
  readonly hayFiltros = computed(() => this.texto().trim().length > 0 || Object.values(this.marcados()).some(v => v.length > 0));

  ngOnChanges(): void {
    const rfc = this.rfc();
    this.marcados.set({ contraparte: [], clase: [], vigencia: [], rfc: rfc ? [rfc] : [] });
    this.cargar();
  }

  cargar(): void {
    this.api.contratos(this.organizacionId()).subscribe({
      next: d => this.datos.set(d),
      error: e => this.error.set(mensajeDeError(e, 'No se pudieron cargar los contratos.')),
    });
  }

  readonly columnasDeFiltro = computed<ColumnaDeFiltro[]>(() => {
    const columna = (clave: string, titulo: string, icono: string, opciones: Opcion[]): ColumnaDeFiltro => ({
      clave, titulo, icono, seleccion: this.marcados()[clave] ?? [],
      opciones: opciones.map(o => ({ ...o, cuantos: this.cuantos(clave, o.clave) })),
    });
    const rfcs = this.marcados()['rfc'];
    return [
      columna('contraparte', 'Con quién', 'bi-people', CONTRAPARTES),
      columna('clase', 'De qué es', 'bi-tags', CLASES),
      columna('vigencia', 'Vigencia', 'bi-calendar-check', VIGENCIAS),
      // Solo aparece cuando se llega desde un ente: así se ve y se quita como cualquier otro filtro
      ...(rfcs.length > 0 ? [columna('rfc', 'RFC', 'bi-person-badge', rfcs.map(r => ({ clave: r, etiqueta: r })))] : []),
    ];
  });

  cambiarFiltro(c: CambioDeFiltro): void {
    this.marcados.set({ ...this.marcados(), [c.columna]: c.seleccion });
  }

  etiqueta(opciones: 'contraparte' | 'clase' | 'vigencia', clave: string | null | undefined): string {
    return etiqueta(opciones === 'contraparte' ? CONTRAPARTES : opciones === 'clase' ? CLASES : VIGENCIAS, clave);
  }

  cuantos(col: string, clave: string): number {
    return filtrar(this.datos()?.contratos ?? [], { ...this.marcados(), [col]: [clave] }, COLUMNAS_DE_CONTRATOS, this.texto(), buscarEnContrato).length;
  }

  marcado(col: string, clave: string): boolean {
    return this.marcados()[col]?.includes(clave) ?? false;
  }

  alternar(col: string, clave: string): void {
    const m = this.marcados();
    const actual = m[col] ?? [];
    this.marcados.set({ ...m, [col]: actual.includes(clave) ? actual.filter(x => x !== clave) : [...actual, clave] });
  }

  limpiar(): void {
    this.marcados.set({ contraparte: [], clase: [], vigencia: [], rfc: [] });
    this.texto.set('');
  }

  abrir(c: ContratoDto): void {
    this.abierto.set(this.abierto() === c.id ? null : c.id);
    this.borrador.set(null);
  }

  nuevo(): void {
    this.abierto.set(null);
    const rfc = this.rfc();
    this.borrador.set({ titulo: '', contraparte: 'proveedor', clase: 'prestacion_de_servicios', rfc });
  }

  /** Una política de la empresa: viáticos, crédito a clientes, uso de vehículos, caja chica… */
  nuevaPolitica(): void {
    this.abierto.set(null);
    this.borrador.set({ titulo: '', contraparte: 'interna', clase: 'politica_interna' });
  }

  editar(c: ContratoDto): void {
    this.borrador.set({ ...c, inicio: c.inicio?.slice(0, 10) ?? null, fin: c.fin?.slice(0, 10) ?? null });
  }

  subirArchivo(evento: Event): void {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    entrada.value = '';
    const b = this.borrador();
    if (!archivo || !b) {
      return;
    }
    this.subiendo.set(true);
    this.documentos.subir(this.organizacionId(), TipoDeDocumento.ControlInterno, archivo).subscribe({
      next: r => {
        this.subiendo.set(false);
        this.borrador.set({ ...b, documentoId: r.documento.id, notas: b.notas });
      },
      error: e => {
        this.subiendo.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo subir el archivo.'));
      },
    });
  }

  verArchivo(c: ContratoDto): void {
    if (!c.documentoId) {
      return;
    }
    this.documentos.descargar(this.organizacionId(), c.documentoId).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        window.open(url, '_blank', 'noopener');
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo abrir el archivo.')),
    });
  }

  guardar(): void {
    const b = this.borrador();
    if (!b) {
      return;
    }
    this.guardando.set(true);
    this.error.set(null);
    const entrada: GuardarContratoDto = {
      ...b,
      rfc: b.contraparte === 'interna' ? null : b.rfc?.trim() || null,
      nombreDeLaContraparte: b.contraparte === 'interna' ? null : b.nombreDeLaContraparte,
      trabajadorId: b.contraparte === 'personal' ? b.trabajadorId || null : null,
      inicio: b.inicio || null,
      fin: b.fin || null,
      monto: b.monto || null,
    };
    this.api.guardarContrato(this.organizacionId(), entrada).subscribe({
      next: c => {
        this.guardando.set(false);
        this.borrador.set(null);
        this.abierto.set(c.id);
        this.cargar();
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar el contrato.'));
      },
    });
  }

  quitar(c: ContratoDto): void {
    if (!confirm(`¿Quitar el contrato «${c.titulo}»? El archivo se queda en tus documentos.`)) {
      return;
    }
    this.api.quitarContrato(this.organizacionId(), c.id).subscribe({
      next: () => { this.abierto.set(null); this.cargar(); },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo quitar.')),
    });
  }
}
