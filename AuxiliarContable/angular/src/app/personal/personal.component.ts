import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnChanges, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro, ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import { COLUMNAS_DE_PERSONAL, Marcados, Opcion, SITUACIONES, TIPOS_DE_CONTRATO_LABORAL, buscarEnPersona, etiqueta, filtrar, valoresDe } from './filtros';
import { GuardarCandidatoDto, PersonaDto, PersonalDto, PersonalService } from './personal.service';

type Borrador =
  | { tipo: 'candidato'; datos: GuardarCandidatoDto }
  | { tipo: 'trabajador'; id: string; puesto: string; area: string; tipoDeContrato: string; finDelContrato: string; domicilio: string };

/**
 * «Mi negocio › Personal»: los trabajadores de Nómina y el posible personal por contratar en una lista, con filtros
 * como en Excel (situación, área, puesto). De la CURP salen edad, sexo y lugar de nacimiento. El salario y lo de la
 * nómina se siguen capturando en Nómina.
 */
@Component({
  selector: 'app-personal',
  standalone: true,
  imports: [FormsModule, DatePipe, NgTemplateOutlet, BarraDeFiltrosComponent],
  templateUrl: './personal.component.html',
  styleUrls: ['./tabla.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PersonalComponent implements OnChanges {
  private readonly api = inject(PersonalService);

  readonly organizacionId = input.required<string>();
  /** Viene de «Entes»: se busca ese RFC. */
  readonly rfc = input<string | null>(null);

  readonly situaciones = SITUACIONES;
  readonly tiposDeContrato = TIPOS_DE_CONTRATO_LABORAL;
  readonly datos = signal<PersonalDto | null>(null);
  readonly error = signal<string | null>(null);
  readonly marcados = signal<Marcados>({ situacion: [], area: [], puesto: [] });
  readonly texto = signal('');
  readonly abierto = signal<string | null>(null);
  readonly borrador = signal<Borrador | null>(null);
  readonly guardando = signal(false);

  readonly areas = computed(() => valoresDe(this.datos()?.personas ?? [], p => p.area));
  readonly puestos = computed(() => valoresDe(this.datos()?.personas ?? [], p => p.puesto));
  readonly visibles = computed(() => filtrar(this.datos()?.personas ?? [], this.marcados(), COLUMNAS_DE_PERSONAL, this.texto(), buscarEnPersona));
  readonly hayFiltros = computed(() => this.texto().trim().length > 0 || Object.values(this.marcados()).some(v => v.length > 0));

  ngOnChanges(): void {
    this.texto.set(this.rfc() ?? '');
    this.cargar();
  }

  cargar(): void {
    this.api.personal(this.organizacionId()).subscribe({
      next: d => this.datos.set(d),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar el personal.')),
    });
  }

  puestoYArea(p: PersonaDto): string {
    return [p.puesto, p.area].filter(x => !!x).join(' · ') || 'Sin puesto';
  }

  situacion(clave: string): string {
    return etiqueta(SITUACIONES, clave);
  }

  tipoDeContrato(clave: string | null | undefined): string {
    return etiqueta(TIPOS_DE_CONTRATO_LABORAL, clave);
  }

  cuantos(col: string, clave: string): number {
    return filtrar(this.datos()?.personas ?? [], { ...this.marcados(), [col]: [clave] }, COLUMNAS_DE_PERSONAL, this.texto(), buscarEnPersona).length;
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
    this.marcados.set({ situacion: [], area: [], puesto: [] });
    this.texto.set('');
  }

  readonly columnasDeFiltro = computed<ColumnaDeFiltro[]>(() => {
    const columna = (clave: string, titulo: string, icono: string, opciones: Opcion[]): ColumnaDeFiltro => ({
      clave, titulo, icono, seleccion: this.marcados()[clave] ?? [],
      opciones: opciones.map(o => ({ ...o, cuantos: this.cuantos(clave, o.clave) })),
    });
    return [
      columna('situacion', 'Situación', 'bi-flag', SITUACIONES),
      columna('area', 'Área', 'bi-diagram-3', this.areas()),
      columna('puesto', 'Puesto', 'bi-briefcase', this.puestos()),
    ];
  });

  cambiarFiltro(c: CambioDeFiltro): void {
    this.marcados.set({ ...this.marcados(), [c.columna]: c.seleccion });
  }

  abrir(p: PersonaDto): void {
    this.abierto.set(this.abierto() === p.id ? null : p.id);
    this.borrador.set(null);
  }

  nuevoCandidato(): void {
    this.abierto.set(null);
    this.borrador.set({ tipo: 'candidato', datos: { nombre: '' } });
  }

  editar(p: PersonaDto): void {
    this.borrador.set(p.tipo === 'candidato'
      ? { tipo: 'candidato', datos: { id: p.id, nombre: p.nombre, curp: p.curp, rfc: p.rfc, puesto: p.puesto, areaDeTrabajo: p.area, telefono: p.telefono, domicilio: p.domicilio, notas: p.notas } }
      : { tipo: 'trabajador', id: p.id, puesto: p.puesto ?? '', area: p.area ?? '', tipoDeContrato: p.tipoDeContrato ?? '',
          finDelContrato: p.finDelContrato?.slice(0, 10) ?? '', domicilio: p.domicilio ?? '' });
  }

  guardar(): void {
    const b = this.borrador();
    if (!b) {
      return;
    }
    this.guardando.set(true);
    this.error.set(null);
    const listo = {
      next: (p: PersonaDto) => {
        this.guardando.set(false);
        this.borrador.set(null);
        this.abierto.set(p.id);
        this.cargar();
      },
      error: (e: unknown) => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    };
    if (b.tipo === 'candidato') {
      this.api.guardarCandidato(this.organizacionId(), b.datos).subscribe(listo);
    } else {
      this.api.guardarDatosLaborales(this.organizacionId(), b.id, {
        puesto: b.puesto || null, areaDeTrabajo: b.area || null, tipoDeContrato: b.tipoDeContrato || null,
        finDelContrato: b.finDelContrato || null, domicilio: b.domicilio || null,
      }).subscribe(listo);
    }
  }

  quitar(p: PersonaDto): void {
    if (!confirm(`¿Quitar a ${p.nombre} del personal por contratar?`)) {
      return;
    }
    this.api.quitarCandidato(this.organizacionId(), p.id).subscribe({
      next: () => { this.abierto.set(null); this.cargar(); },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo quitar.')),
    });
  }
}
