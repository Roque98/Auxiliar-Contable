import { CurrencyPipe, DecimalPipe, LowerCasePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnChanges, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { EnteDto, EntesDto, EntesService, GuardarEnteDto } from './entes.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro, ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import { DATOS, FILTROS_VACIOS, Filtros, PAPELES, TIPOS, cuantosCon, filtrar } from './filtros';

/**
 * «Mi negocio › Entes»: todos con quien opera el negocio, uno por RFC, con lo que se le compra o vende, a qué cuentas va
 * (mercancía, gasto, activo…), lo que se debe y su constancia. Filtros que se combinan, como en Excel. Al abrir uno se
 * ven y cambian sus datos, y de ahí su ficha de proveedor o de cliente.
 */
@Component({
  selector: 'app-entes',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DecimalPipe, LowerCasePipe, NgTemplateOutlet, BarraDeFiltrosComponent],
  templateUrl: './entes.component.html',
  styleUrls: ['./entes.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EntesComponent implements OnChanges {
  private readonly api = inject(EntesService);

  readonly organizacionId = input.required<string>();
  readonly anio = input.required<number>();
  readonly mes = input.required<number>();
  readonly verProveedor = output<string>();
  readonly verCliente = output<string>();
  readonly verContratos = output<string>();
  readonly verPersonal = output<string>();

  readonly papeles = PAPELES;
  readonly tipos = TIPOS;
  readonly datosFiltro = DATOS;

  readonly datos = signal<EntesDto | null>(null);
  readonly error = signal<string | null>(null);
  readonly filtros = signal<Filtros>(FILTROS_VACIOS);
  readonly abierto = signal<string | null>(null);
  readonly borrador = signal<GuardarEnteDto | null>(null);
  readonly guardando = signal(false);
  readonly leyendo = signal(false);
  readonly aviso = signal<string | null>(null);

  readonly visibles = computed(() => filtrar(this.datos()?.entes ?? [], this.filtros()));
  readonly hayFiltros = computed(() => {
    const f = this.filtros();
    return f.texto.trim().length > 0 || f.papeles.length + f.tipos.length + f.datos.length > 0;
  });

  ngOnChanges(): void {
    this.cargar();
  }

  cargar(): void {
    this.error.set(null);
    this.api.lista(this.organizacionId(), this.anio(), this.mes()).subscribe({
      next: d => this.datos.set(d),
      error: e => this.error.set(mensajeDeError(e, 'No se pudieron cargar los entes.')),
    });
  }

  cuantos(grupo: 'papeles' | 'tipos' | 'datos', clave: string): number {
    return cuantosCon(this.datos()?.entes ?? [], this.filtros(), grupo, clave);
  }

  marcado(grupo: 'papeles' | 'tipos' | 'datos', clave: string): boolean {
    return this.filtros()[grupo].includes(clave);
  }

  alternar(grupo: 'papeles' | 'tipos' | 'datos', clave: string): void {
    const f = this.filtros();
    const actual = f[grupo];
    this.filtros.set({ ...f, [grupo]: actual.includes(clave) ? actual.filter(x => x !== clave) : [...actual, clave] });
  }

  buscar(texto: string): void {
    this.filtros.set({ ...this.filtros(), texto });
  }

  readonly columnasDeFiltro = computed<ColumnaDeFiltro[]>(() => {
    const columna = (clave: 'papeles' | 'tipos' | 'datos', titulo: string, icono: string, opciones: { clave: string; etiqueta: string }[]): ColumnaDeFiltro => ({
      clave, titulo, icono, seleccion: this.filtros()[clave],
      opciones: opciones.map(o => ({ ...o, cuantos: this.cuantos(clave, o.clave) })),
    });
    return [
      columna('papeles', 'Qué es', 'bi-diagram-2', this.papeles),
      columna('tipos', 'A qué va lo que le compras', 'bi-pie-chart', this.tipos),
      columna('datos', 'Datos', 'bi-card-checklist', this.datosFiltro),
    ];
  });

  cambiarFiltro(c: CambioDeFiltro): void {
    this.filtros.set({ ...this.filtros(), [c.columna]: c.seleccion });
  }

  limpiar(): void {
    this.filtros.set(FILTROS_VACIOS);
  }

  etiquetaDePapel(clave: string): string {
    return PAPELES.find(p => p.clave === clave)?.etiqueta ?? clave;
  }

  abrir(e: EnteDto): void {
    if (this.abierto() === e.rfc) {
      this.abierto.set(null);
      this.borrador.set(null);
      return;
    }
    this.abierto.set(e.rfc);
    this.borrador.set(null);
    this.aviso.set(null);
  }

  editar(e: EnteDto | null): void {
    this.aviso.set(null);
    this.borrador.set(e
      ? { rfc: e.rfc, nombre: e.nombre, nombreComercial: e.nombreComercial, regimen: e.regimen, codigoPostal: e.codigoPostal,
          domicilio: e.domicilio, actividad: e.actividad, ligaDeFacturacion: e.ligaDeFacturacion, notas: e.notas }
      : { rfc: '', nombre: '' });
    if (!e) {
      this.abierto.set(null);
    }
  }

  cambiar(campo: keyof GuardarEnteDto, valor: string): void {
    const b = this.borrador();
    if (b) {
      this.borrador.set({ ...b, [campo]: valor });
    }
  }

  guardar(): void {
    const b = this.borrador();
    if (!b) {
      return;
    }
    this.guardando.set(true);
    this.error.set(null);
    this.api.guardar(this.organizacionId(), b).subscribe({
      next: g => {
        this.guardando.set(false);
        this.borrador.set(null);
        this.abierto.set(g.rfc);
        this.aviso.set('Guardado.');
        this.cargar();
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    });
  }

  leerConstancia(evento: Event): void {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    entrada.value = '';
    if (!archivo) {
      return;
    }
    this.leyendo.set(true);
    this.error.set(null);
    this.api.leerConstancia(this.organizacionId(), archivo).subscribe({
      next: g => {
        this.leyendo.set(false);
        this.abierto.set(g.rfc);
        this.borrador.set(null);
        this.aviso.set(`Leímos la constancia de ${g.nombre}.`);
        this.cargar();
      },
      error: e => {
        this.leyendo.set(false);
        this.error.set(mensajeDeError(e, 'No pudimos leer la constancia.'));
      },
    });
  }
}
