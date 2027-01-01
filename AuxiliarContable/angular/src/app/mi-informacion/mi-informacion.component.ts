import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { ModoContador } from '../shared/modo-contador';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { SELECTOR_DE_CLIENTE_ARRIBA } from './selector-de-cliente';

interface Pestana {
  ruta: string;
  nombre: string;
  icono: string;
  /** Las formas de dar esa información (sub-pestañas). */
  formas: { ruta: string; nombre: string; detalle?: string; aparte?: boolean }[];
  /** A dónde lleva la pestaña (la primera forma), si no es su ruta. */
  entrada?: string;
  /** Texto que explica en qué se parecen y en qué se distinguen las formas. */
  explicacion?: string;
}

/**
 * «Mi información»: todo lo que el cliente le da al despacho, en un solo lugar. Facturas (subir XML o PDF, pedir
 * factura), Dinero (estados de cuenta y comprobantes, efectivo y crédito), Control interno (tickets y notas, el
 * expediente de cada gasto) y Todo (cada operación con sus tres patas). El cliente elegido viaja en `?cliente=`.
 */
@Component({
  selector: 'app-mi-informacion',
  standalone: true,
  imports: [FormsModule, RouterLink, RouterLinkActive, RouterOutlet],
  // Las pestañas esconden su propio selector de cliente: está arriba, uno solo para todas.
  providers: [{ provide: SELECTOR_DE_CLIENTE_ARRIBA, useValue: true }],
  templateUrl: './mi-informacion.component.html',
  styleUrls: ['./mi-informacion.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MiInformacionComponent {
  private readonly router = inject(Router);
  readonly modo = inject(ModoContador);
  private readonly ruta = inject(ActivatedRoute);
  private readonly perfiles = inject(PerfilFiscalService);

  /** Los clientes que ve quien entra (el de prueba y los del despacho); el selector sale si son dos o más. */
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);

  /** El cliente elegido viaja en ?cliente=; al cambiarlo, la pestaña se vuelve a abrir con él. */
  readonly clienteId = toSignal(this.ruta.queryParamMap.pipe(map(q => q.get('cliente'))), { initialValue: null as string | null });

  constructor() {
    this.perfiles.clientes().subscribe({ next: lista => this.clientes.set(lista), error: () => this.clientes.set([]) });
  }

  elegirCliente(id: string | null): void {
    void this.router.navigate([], { relativeTo: this.ruta.firstChild ?? this.ruta, queryParams: { cliente: id }, queryParamsHandling: 'merge' });
  }

  readonly pestanas: Pestana[] = [
    { ruta: 'periodo', nombre: 'De una vez', icono: 'bi-calendar-week', formas: [] },
    {
      ruta: 'facturas', nombre: 'Facturas', icono: 'bi-receipt', entrada: 'facturas/automatica',
      formas: [
        { ruta: 'facturas/automatica', nombre: '1 · Descarga automática', detalle: 'El sistema las baja solo del SAT con la e.firma que guardaste en Contraseñas. Tú no haces nada.' },
        { ruta: 'facturas/descargador', nombre: '2 · Descargador SAT', detalle: 'Nos dices qué bajar (mes o días, emitidas o recibidas) y con tu contraseña del SAT el despacho entra al portal y las baja por ti.' },
        { ruta: 'facturas', nombre: '3 · Subir XML o PDF · Mis facturas', detalle: 'Tú las subes desde tu celular o tu computadora. Aquí también ves todas tus facturas.' },
        { ruta: 'facturas/pedir', nombre: 'Pedir factura', detalle: 'Esto es otra cosa: le pides al despacho que haga la factura por ti, sea una que emites (lo que vendes) o una que recibes (lo que compras).', aparte: true },
      ],
      explicacion: 'Las tres primeras son tres formas diferentes de hacer lo mismo: que tus facturas emitidas y recibidas lleguen al sistema. Lo que cambia es quién las trae. Si una factura llega por más de un camino, se reconoce por su folio fiscal y no se cuenta dos veces.',
    },
    {
      ruta: 'dinero', nombre: 'Dinero', icono: 'bi-bank',
      formas: [
        { ruta: 'dinero', nombre: 'Estados de cuenta y transferencias' },
        { ruta: 'dinero/efectivo', nombre: 'Efectivo y crédito' },
      ],
    },
    {
      ruta: 'control', nombre: 'Control interno', icono: 'bi-clipboard-check',
      formas: [
        { ruta: 'control', nombre: 'Tickets y notas' },
        { ruta: 'control/expedientes', nombre: 'Expediente de cada gasto' },
      ],
    },
    { ruta: 'nomina', nombre: 'Nómina', icono: 'bi-people', formas: [] },
    { ruta: 'todo', nombre: 'Bitácora de conciliación', icono: 'bi-diagram-3', formas: [] },
  ];

  /** En modo contador la subida de golpe se llama «Carga del contador». */
  nombreDe(p: Pestana): string {
    return p.ruta === 'periodo' && this.modo.activo() ? 'Carga del contador' : p.nombre;
  }

  /** La pestaña en la que se está (primer tramo después de /mi-informacion). */
  private readonly seccion = toSignal(
    this.router.events.pipe(
      filter(e => e instanceof NavigationEnd),
      startWith(null),
      map(() => this.router.url.split('?')[0].split('/')[2] ?? 'facturas'),
    ),
    { initialValue: 'facturas' },
  );

  formas(): Pestana['formas'] {
    return this.pestanaActual()?.formas ?? [];
  }

  seccionActual(): string {
    return this.seccion();
  }

  pestanaActual(): Pestana | undefined {
    return this.pestanas.find(p => p.ruta === this.seccion());
  }
}
