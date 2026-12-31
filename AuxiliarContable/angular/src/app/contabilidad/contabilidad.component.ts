import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DocumentosService } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { auxiliarDe, RenglonDeBalanzaDto } from '../mesa/auxiliar';
import { renglonesDeResultado, renglonesDeSituacion } from '../mesa/estados';
import { ContabilidadElectronicaDto, MesaService } from '../mesa/mesa.service';
import { RenglonesComponent } from '../mesa/renglones.component';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { BitacoraContableDto, BitacoraFiscalService } from '../sistema/bitacora-fiscal.service';
import { CatalogoContableDto, LibrosContablesService } from './libros.service';
import { MESES_CORTOS, aniosDesde, arbol, mesDisponible, polizas } from './libros';

type Pestana = 'catalogo' | 'polizas' | 'balanza' | 'estados' | 'auxiliares';

/**
 * «Contabilidad» (hoja «contabilidad y notas» del Excel): la contabilidad ya estructurada y formal, como en un sistema
 * contable. Pestañas de catálogo, pólizas, balanza, estados financieros y auxiliares; abajo, los años desde el inicio de
 * operaciones y los meses. El catálogo se puede subir desde el principio, aunque todavía no haya pólizas.
 */
@Component({
  selector: 'app-contabilidad',
  imports: [FormsModule, DecimalPipe, RouterLink, RenglonesComponent],
  templateUrl: './contabilidad.component.html',
  styleUrl: './contabilidad.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContabilidadComponent implements OnInit {
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly libros = inject(LibrosContablesService);
  private readonly bitacora = inject(BitacoraFiscalService);
  private readonly mesa = inject(MesaService);
  private readonly documentos = inject(DocumentosService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES_CORTOS;
  readonly hoy = new Date();
  readonly pestanas: { clave: Pestana; titulo: string; icono: string }[] = [
    { clave: 'catalogo', titulo: 'Catálogo de cuentas', icono: 'bi-list-ol' },
    { clave: 'polizas', titulo: 'Pólizas', icono: 'bi-journal-text' },
    { clave: 'balanza', titulo: 'Balanza de comprobación', icono: 'bi-calculator' },
    { clave: 'estados', titulo: 'Estados financieros', icono: 'bi-file-earmark-bar-graph' },
    { clave: 'auxiliares', titulo: 'Auxiliares', icono: 'bi-list-columns' },
  ];

  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly pestana = signal<Pestana>('polizas');
  readonly anio = signal(new Date().getFullYear());
  readonly mes = signal(new Date().getMonth() + 1);
  readonly tipoPoliza = signal<string>('todas');

  readonly catalogo = signal<CatalogoContableDto | null>(null);
  readonly pol = signal<BitacoraContableDto | null>(null);
  readonly electronica = signal<ContabilidadElectronicaDto | null>(null);
  readonly cuentaAuxiliar = signal<string | null>(null);
  readonly cargando = signal(false);
  readonly subiendo = signal(false);
  readonly error = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly inicio = computed(() => this.catalogo()?.inicioDeOperaciones ?? null);
  readonly anios = computed(() => aniosDesde(this.inicio(), this.hoy));
  readonly cuentas = computed(() => arbol(this.catalogo()?.cuentas ?? []));
  readonly todasLasPolizas = computed(() => polizas(this.pol()?.renglones ?? []));
  readonly polizasVisibles = computed(() => this.tipoPoliza() === 'todas' ? this.todasLasPolizas() : this.todasLasPolizas().filter(p => p.tipo === this.tipoPoliza()));
  readonly cuentaPorTipo = computed(() => {
    const c: Record<string, number> = {};
    for (const p of this.todasLasPolizas()) c[p.tipo] = (c[p.tipo] ?? 0) + 1;
    return c;
  });
  readonly balanza = computed(() => this.electronica()?.resultado.balanza ?? []);
  readonly sumasBalanza = computed(() => this.balanza().filter(b => b.nivel === 1).reduce(
    (s, b) => ({ inicial: s.inicial + b.saldoInicial, debe: s.debe + b.debe, haber: s.haber + b.haber, final: s.final + b.saldoFinal }),
    { inicial: 0, debe: 0, haber: 0, final: 0 }));
  readonly resultado = computed(() => { const e = this.electronica()?.resultado.estados; return e ? renglonesDeResultado(e) : []; });
  readonly situacion = computed(() => { const e = this.electronica()?.resultado.estados; return e ? renglonesDeSituacion(e) : []; });
  readonly auxiliar = computed(() => {
    const c = this.balanza().find(b => b.cuenta === this.cuentaAuxiliar());
    return c ? auxiliarDe(c, this.electronica()?.resultado.movimientos ?? []) : null;
  });

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    const p = q.get('vista') as Pestana | null;
    if (p && this.pestanas.some(x => x.clave === p)) this.pestana.set(p);
    if (Number(q.get('anio'))) this.anio.set(Number(q.get('anio')));
    if (Number(q.get('mes'))) this.mes.set(Number(q.get('mes')));
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const c = lista.find(x => x.id === q.get('cliente')) ?? (lista.length === 1 ? lista[0] : null);
        if (c) this.elegir(c.id);
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string | null): void {
    this.clienteId.set(id);
    this.catalogo.set(null);
    this.recordar();
    if (!id) return;
    this.libros.catalogo(id).subscribe({
      next: c => this.catalogo.set(c),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo leer el catálogo de cuentas.')),
    });
    this.cargar();
  }

  ver(p: Pestana): void { this.pestana.set(p); this.recordar(); this.cargar(); }
  periodo(anio: number, mes: number): void {
    if (!mesDisponible(anio, mes, this.inicio(), this.hoy)) return;
    this.anio.set(anio);
    this.mes.set(mes);
    this.recordar();
    this.pol.set(null);
    this.electronica.set(null);
    this.cargar();
  }
  elegirAnio(anio: number): void {
    let mes = this.mes();
    while (mes > 1 && !mesDisponible(anio, mes, this.inicio(), this.hoy)) mes--;
    while (mes < 12 && !mesDisponible(anio, mes, this.inicio(), this.hoy)) mes++;
    this.periodo(anio, mes);
  }
  disponible(mes: number): boolean { return mesDisponible(this.anio(), mes, this.inicio(), this.hoy); }

  private recordar(): void {
    void this.router.navigate([], {
      queryParams: { cliente: this.clienteId(), vista: this.pestana(), anio: this.anio(), mes: this.mes() }, replaceUrl: true,
    });
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) return;
    this.error.set(null);
    const p = this.pestana();
    if (p === 'polizas' && !this.pol()) {
      this.cargando.set(true);
      this.bitacora.polizas(id, this.anio(), this.mes()).subscribe({
        next: d => { this.pol.set(d); this.cargando.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudieron leer las pólizas.')); this.cargando.set(false); },
      });
    } else if ((p === 'balanza' || p === 'estados' || p === 'auxiliares') && !this.electronica()) {
      this.cargando.set(true);
      this.mesa.contabilidadElectronica(id, this.anio(), this.mes()).subscribe({
        next: d => { this.electronica.set(d); this.cargando.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudo armar la balanza de este mes.')); this.cargando.set(false); },
      });
    }
  }

  /** Sube el XML del catálogo (Anexo 24). Desde ese momento las pólizas nuevas usan esas cuentas. */
  subirCatalogo(evento: Event): void {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    const id = this.clienteId();
    entrada.value = '';
    if (!archivo || !id) return;
    this.subiendo.set(true);
    this.aviso.set(null);
    this.documentos.subir(id, TipoDeDocumento.CatalogoDeCuentas, archivo).subscribe({
      next: () => {
        this.subiendo.set(false);
        this.aviso.set('Catálogo subido. Las pólizas que se generen desde ahora usan tus cuentas.');
        this.libros.catalogo(id).subscribe({ next: c => this.catalogo.set(c) });
      },
      error: e => { this.subiendo.set(false); this.error.set(mensajeDeError(e, 'No se pudo subir el catálogo.')); },
    });
  }

  verAuxiliar(b: RenglonDeBalanzaDto): void { this.cuentaAuxiliar.set(b.cuenta); this.pestana.set('auxiliares'); this.recordar(); }

  imprimir(): void { window.print(); }
}
