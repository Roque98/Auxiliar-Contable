import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DocumentosService, TipoDeDocumento } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro, ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import { FiltrosDeNomina, GENERAL, agrupar, filtrar } from './agrupar';
import { DocumentoDeNominaDto, ExpedienteDeNominaDto, ExpedienteNominaService, MATERIAS, tituloDeMateria } from './expediente-nomina.service';
import { SELECTOR_DE_CLIENTE_ARRIBA } from '../mi-informacion/selector-de-cliente';

const SIN_FILTROS: FiltrosDeNomina = { texto: '', trabajadores: [], materias: [], periodos: [] };

/**
 * «Mi información › Nómina» (Excel «Para claudio»): todo lo de nómina en un lugar. Primero «Información en general»
 * (la matriz: lo que afecta a todos) y luego cada trabajador con lo suyo, cada documento con su materia (LFT, LISR,
 * IMSS, INFONAVIT, FONACOT, previsión social, otros), periodo y fundamento. Los recibos timbrados entran solos.
 */
@Component({
  selector: 'app-expediente-nomina',
  imports: [FormsModule, CurrencyPipe, RouterLink, BarraDeFiltrosComponent],
  templateUrl: './expediente-nomina.component.html',
  styleUrl: './expediente-nomina.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExpedienteNominaComponent implements OnInit {
  /** Dentro de «Mi información» el selector de cliente está arriba, no aquí. */
  readonly selectorArriba = inject(SELECTOR_DE_CLIENTE_ARRIBA, { optional: true }) ?? false;
  private readonly api = inject(ExpedienteNominaService);
  private readonly documentos = inject(DocumentosService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly materias = MATERIAS;
  readonly tituloDeMateria = tituloDeMateria;
  readonly anios = [0, 1, 2, 3].map(n => new Date().getFullYear() - n);

  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  anio = new Date().getFullYear();
  readonly datos = signal<ExpedienteDeNominaDto | null>(null);
  readonly cargando = signal(false);
  readonly subiendo = signal(false);
  readonly error = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);
  readonly filtros = signal<FiltrosDeNomina>(SIN_FILTROS);
  readonly abiertos = signal<Set<string>>(new Set([GENERAL]));

  /** El documento que se corrige y su borrador. */
  readonly corrigiendo = signal<string | null>(null);
  borrador = { materia: 'otros', detalle: '', periodo: '', trabajadores: [] as string[], nota: '' };

  readonly visibles = computed(() => { const d = this.datos(); return d ? filtrar(d, this.filtros()) : []; });
  readonly grupos = computed(() => {
    const d = this.datos();
    if (!d) return [];
    const hayFiltro = this.filtros() !== SIN_FILTROS;
    return agrupar(d, this.visibles()).filter(g => g.clave === GENERAL || g.docs.length || !hayFiltro);
  });

  readonly columnas = computed<ColumnaDeFiltro[]>(() => {
    const d = this.datos();
    if (!d) return [];
    const f = this.filtros();
    const cuantos = (pred: (x: DocumentoDeNominaDto) => boolean) => d.documentos.filter(pred).length;
    const periodos = [...new Set(d.documentos.map(x => x.periodo).filter((p): p is string => !!p))].sort().reverse();
    return [
      { clave: 'trabajadores', titulo: 'Trabajador', icono: 'bi-person', seleccion: f.trabajadores, opciones: [
        { clave: GENERAL, etiqueta: 'Información en general', cuantos: cuantos(x => !x.trabajadorId) },
        ...d.trabajadores.map(t => ({ clave: t.id, etiqueta: t.nombre, cuantos: cuantos(x => x.trabajadorId === t.id) })),
      ] },
      { clave: 'materias', titulo: 'Materia', icono: 'bi-bookmark', seleccion: f.materias,
        opciones: MATERIAS.map(m => ({ clave: m.clave, etiqueta: m.titulo, cuantos: cuantos(x => x.materia === m.clave) })) },
      { clave: 'periodos', titulo: 'Periodo', icono: 'bi-calendar3', seleccion: f.periodos,
        opciones: periodos.map(p => ({ clave: p, etiqueta: p, cuantos: cuantos(x => x.periodo === p) })) },
    ];
  });

  ngOnInit(): void {
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const pedido = this.ruta.snapshot.queryParamMap.get('cliente');
        const c = lista.find(x => x.id === pedido) ?? (lista.length === 1 ? lista[0] : null);
        if (c) this.elegir(c.id);
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string | null): void {
    this.clienteId.set(id);
    void this.router.navigate([], { queryParams: { cliente: id }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) return;
    this.cargando.set(true);
    this.api.expediente(id, this.anio).subscribe({
      next: d => { this.datos.set(d); this.cargando.set(false); },
      error: e => { this.error.set(mensajeDeError(e, 'No se pudo cargar la nómina.')); this.cargando.set(false); },
    });
  }

  buscar(texto: string): void { this.filtros.set({ ...this.filtros(), texto }); }
  cambiarFiltro(c: CambioDeFiltro): void { this.filtros.set({ ...this.filtros(), [c.columna]: c.seleccion }); }
  limpiar(): void { this.filtros.set(SIN_FILTROS); }

  alternar(clave: string): void {
    const s = new Set(this.abiertos());
    if (s.has(clave)) s.delete(clave); else s.add(clave);
    this.abiertos.set(s);
  }

  async subir(evento: Event): Promise<void> {
    const entrada = evento.target as HTMLInputElement;
    const archivos = Array.from(entrada.files ?? []).slice(0, 30);
    entrada.value = '';
    const id = this.clienteId();
    if (!id || !archivos.length) return;
    this.subiendo.set(true);
    this.error.set(null);
    const hoy = new Date();
    let bien = 0;
    for (const a of archivos) {
      try {
        await firstValueFrom(this.documentos.subir(id, TipoDeDocumento.Nomina, a, hoy.getFullYear(), hoy.getMonth() + 1));
        bien++;
      } catch (e) {
        this.error.set(`${a.name}: ${mensajeDeError(e, 'No se pudo subir.')}`);
      }
    }
    this.subiendo.set(false);
    this.aviso.set(bien ? `Subí ${bien} archivo${bien === 1 ? '' : 's'} y los acomodé por trabajador. Revisa que estén bien.` : null);
    this.anio = hoy.getFullYear();
    this.cargar();
  }

  corregir(d: DocumentoDeNominaDto): void {
    const filas = this.datos()?.documentos.filter(x => x.documentoId === d.documentoId) ?? [d];
    this.borrador = {
      materia: d.materia, detalle: d.detalle ?? '', periodo: d.periodo ?? '', nota: d.nota ?? '',
      trabajadores: filas.map(x => x.trabajadorId).filter((x): x is string => !!x),
    };
    this.corrigiendo.set(d.documentoId);
  }

  marcar(trabajador: string, si: boolean): void {
    this.borrador.trabajadores = si ? [...this.borrador.trabajadores, trabajador] : this.borrador.trabajadores.filter(t => t !== trabajador);
  }

  guardar(): void {
    const id = this.clienteId();
    const doc = this.corrigiendo();
    if (!id || !doc) return;
    this.subiendo.set(true);
    this.api.clasificar(id, doc, {
      materia: this.borrador.materia, detalle: this.borrador.detalle.trim() || null, periodo: this.borrador.periodo.trim() || null,
      trabajadores: this.borrador.trabajadores, nota: this.borrador.nota.trim() || null,
    }).subscribe({
      next: d => {
        this.datos.set(d);
        this.corrigiendo.set(null);
        this.subiendo.set(false);
      },
      error: e => { this.error.set(mensajeDeError(e, 'No se pudo guardar.')); this.subiendo.set(false); },
    });
  }
}
