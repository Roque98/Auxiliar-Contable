import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { CosaQueCuentaDto, GrupoDeTemasDto, LoQueCuentaDto, LoQueCuentaService, TemaDto, TerceroDeLasFacturasDto } from './lo-que-cuenta.service';
import { NUEVO, TEMAS_DE_PESTANA, filtrar, temaDe } from './temas';

/** Lo que se está escribiendo: una cosa nueva de un tema o una que ya estaba. */
interface Borrador {
  id: string | null;
  tema: TemaDto;
  titulo: string;
  rfc: string;
  texto: string;
}

/**
 * «Platícame de…»: el cliente cuenta, uno por uno, sus proveedores frecuentes y cómo les compra, sus clientes, bancos,
 * inventarios y rentas (cada pestaña de «Mi negocio» con el suyo) y, en «Más sobre mí», cualquier otra cosa: los temas
 * recomendados por estado financiero, las cuentas del catálogo o algo nuevo con su título, que la plataforma revisa.
 * Todo lo lee el asistente.
 */
@Component({
  selector: 'app-lo-que-cuenta',
  standalone: true,
  imports: [CurrencyPipe, FormsModule],
  templateUrl: './lo-que-cuenta.component.html',
  styleUrls: ['./lo-que-cuenta.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoQueCuentaComponent {
  private readonly api = inject(LoQueCuentaService);

  readonly organizacionId = input.required<string>();
  /** El tema de la pestaña (proveedores, clientes…); sin tema es «Más sobre mí». */
  readonly tema = input<string | null>(null);

  readonly datos = signal<LoQueCuentaDto | null>(null);
  readonly grupos = signal<GrupoDeTemasDto[]>([]);
  readonly borrador = signal<Borrador | null>(null);
  readonly eligiendo = signal(false);
  readonly busqueda = signal('');
  readonly guardando = signal(false);
  readonly leyendo = signal(false);
  /** Lo que se leyó de la constancia (régimen y C.P.), para enseñarlo al prellenar. */
  readonly deLaConstancia = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly nuevo = NUEVO;

  readonly titulo = computed(() => {
    const t = this.tema();
    return t ? TEMAS_DE_PESTANA[t]?.titulo ?? 'Platícame' : 'Más sobre mí';
  });
  readonly temaFijo = computed(() => {
    const t = this.tema();
    return t ? temaDe(this.grupos(), t) ?? null : null;
  });
  /** En una pestaña, lo de su tema; en «Más sobre mí», todo lo que no tiene pestaña. */
  readonly cosas = computed(() => {
    const t = this.tema();
    const lista = this.datos()?.cosas ?? [];
    return t ? lista.filter(c => c.tema === t) : lista.filter(c => !TEMAS_DE_PESTANA[c.tema]);
  });
  readonly filtrados = computed(() => filtrar(this.grupos(), this.busqueda()));
  readonly recomendados = computed(() => this.filtrados().filter(g => g.estado !== 'Más cuentas del catálogo'));
  readonly delCatalogo = computed(() => this.filtrados().filter(g => g.estado === 'Más cuentas del catálogo'));
  readonly hayPendientes = computed(() => this.cosas().some(c => c.estadoDeRevision === 'pendiente'));
  private reintento: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    effect(() => this.cargar(this.organizacionId()));
    this.api.temas().subscribe({ next: g => this.grupos.set(g), error: () => undefined });
  }

  private cargar(id: string, silencioso = false): void {
    if (!silencioso) {
      this.datos.set(null);
      this.borrador.set(null);
      this.error.set(null);
    }
    this.api.get(id).subscribe({
      next: d => {
        this.datos.set(d);
        // Lo nuevo se revisa en segundo plano: se vuelve a preguntar en un rato
        if (this.reintento) {
          clearTimeout(this.reintento);
        }
        this.reintento = this.hayPendientes() ? setTimeout(() => this.cargar(id, true), 15000) : null;
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar lo que contaste.')),
    });
  }

  agregar(tema: TemaDto): void {
    this.eligiendo.set(false);
    this.busqueda.set('');
    this.deLaConstancia.set(null);
    this.borrador.set({ id: null, tema, titulo: '', rfc: '', texto: '' });
  }

  editar(c: CosaQueCuentaDto): void {
    const tema = temaDe(this.grupos(), c.tema) ?? { ...NUEVO, clave: c.tema, nombre: c.nombreDelTema };
    this.borrador.set({ id: c.id, tema, titulo: c.titulo, rfc: c.rfc ?? '', texto: c.texto });
  }

  cambiar(campo: 'titulo' | 'rfc' | 'texto', valor: string): void {
    const b = this.borrador();
    if (b) {
      this.borrador.set({ ...b, [campo]: valor });
    }
  }

  cancelar(): void {
    this.borrador.set(null);
    this.error.set(null);
  }

  guardar(): void {
    const b = this.borrador();
    if (!b || this.guardando() || !b.titulo.trim()) {
      return;
    }
    this.guardando.set(true);
    this.error.set(null);
    this.api.guardar(this.organizacionId(), { id: b.id, tema: b.tema.clave, titulo: b.titulo, rfc: b.rfc || null, texto: b.texto }).subscribe({
      next: () => {
        this.guardando.set(false);
        this.borrador.set(null);
        this.cargar(this.organizacionId(), true);
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    });
  }

  /** «Sí, es él»: guarda el RFC del que se encontró en sus facturas. */
  esEste(c: CosaQueCuentaDto, t: TerceroDeLasFacturasDto): void {
    this.api.guardar(this.organizacionId(), { id: c.id, titulo: c.titulo, rfc: t.rfc, texto: c.texto }).subscribe({
      next: () => this.cargar(this.organizacionId(), true),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo guardar.')),
    });
  }

  /** Prellena nombre y RFC con la constancia de situación fiscal del proveedor (no se guarda el archivo). */
  leerConstancia(evento: Event): void {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    entrada.value = '';
    const b = this.borrador();
    if (!archivo || !b) {
      return;
    }
    this.leyendo.set(true);
    this.error.set(null);
    this.api.leerConstancia(this.organizacionId(), archivo).subscribe({
      next: d => {
        this.leyendo.set(false);
        const actual = this.borrador();
        if (actual) {
          this.borrador.set({ ...actual, titulo: d.nombre, rfc: d.rfc });
        }
        this.deLaConstancia.set([d.regimen, d.codigoPostal ? `C.P. ${d.codigoPostal}` : null].filter(Boolean).join(' · ') || null);
      },
      error: e => {
        this.leyendo.set(false);
        this.error.set(mensajeDeError(e, 'No pudimos leer la constancia.'));
      },
    });
  }

  quitar(c: CosaQueCuentaDto): void {
    this.api.quitar(this.organizacionId(), c.id).subscribe({
      next: () => this.cargar(this.organizacionId(), true),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo quitar.')),
    });
  }

  /** «Nombre del proveedor», «Título»… */
  etiquetaDelTitulo(t: TemaDto): string {
    return t.clave === NUEVO.clave ? 'Título' : t.conRfc ? 'Nombre' : '¿Qué es? (un nombre corto)';
  }
}
