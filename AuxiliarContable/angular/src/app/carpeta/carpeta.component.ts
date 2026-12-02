import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, OnDestroy, OnInit, inject, signal, viewChild } from '@angular/core';
import type { PDFDocumentProxy } from 'pdfjs-dist';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { mesPorOmision } from '../concentrado/concentrado';
import { MESES } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { CarpetaDelMesDto, CarpetaService } from './carpeta.service';
import { seccionDeLaHoja, seccionesDe } from './hojeador';

/**
 * «Carpeta»: el registrador del mes como lo guarda el contador (estados de cuenta, ingresos y egresos del día 1 al
 * último, cada uno con su factura, ticket y transacción). En pantalla es una carpeta de palanca que se abre; el PDF es
 * tamaño carta para imprimirlo y tenerlo en físico sin ir a dejarlo.
 */
/**
 * El trabajador de pdf.js como URL de módulo. Se baja y se envuelve en un Blob «text/javascript» porque nginx sirve los
 * .mjs como application/octet-stream y el navegador rechaza así un módulo. Una sola vez por sesión.
 */
let trabajador: Promise<string> | null = null;
function urlDelTrabajador(): Promise<string> {
  trabajador ??= fetch('/assets/pdfjs/pdf.worker.min.mjs')
    .then(r => (r.ok ? r.text() : Promise.reject(new Error('No se pudo cargar el visor de PDF.'))))
    .then(js => URL.createObjectURL(new Blob([js], { type: 'text/javascript' })))
    .catch(e => {
      trabajador = null;
      throw e;
    });
  return trabajador;
}

@Component({
  selector: 'app-carpeta',
  standalone: true,
  imports: [CurrencyPipe, FormsModule],
  templateUrl: './carpeta.component.html',
  styleUrls: ['./carpeta.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CarpetaComponent implements OnInit, OnDestroy {
  private readonly api = inject(CarpetaService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES;
  readonly anios = Array.from({ length: 4 }, (_, i) => new Date().getFullYear() - i);
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  anio = mesPorOmision(new Date()).anio;
  mes = mesPorOmision(new Date()).mes;

  readonly carpeta = signal<CarpetaDelMesDto | null>(null);
  readonly abierta = signal(false);
  readonly bajando = signal(false);
  readonly error = signal<string | null>(null);

  // ------------------------------------------------ hojear (pdf.js en el navegador)
  readonly lienzo = viewChild<ElementRef<HTMLCanvasElement>>('lienzo');
  readonly volteo = viewChild<ElementRef<HTMLCanvasElement>>('volteo');
  readonly hojeando = signal(false);
  readonly cargandoHojas = signal(false);
  readonly hoja = signal(1);
  readonly totalDeHojas = signal(0);
  readonly secciones = signal<Record<string, number>>({});
  readonly seccion = signal<string | null>(null);
  readonly volteando = signal<'adelante' | 'atras' | null>(null);
  readonly grande = signal(false);
  private pdf: PDFDocumentProxy | null = null;
  private blob: Blob | null = null;
  private tocadoX: number | null = null;

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    const anio = Number(q.get('anio'));
    const mes = Number(q.get('mes'));
    if (anio > 2000 && mes >= 1 && mes <= 12) {
      this.anio = anio;
      this.mes = mes;
    }
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const elegido = lista.find(c => c.id === q.get('cliente')) ?? (lista.length === 1 ? lista[0] : null);
        if (elegido) {
          this.elegir(elegido.id);
        }
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string): void {
    this.clienteId.set(id);
    void this.router.navigate([], { queryParams: { cliente: id }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cambiarMes(): void {
    void this.router.navigate([], { queryParams: { anio: this.anio, mes: this.mes }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  ngOnDestroy(): void {
    void this.pdf?.destroy();
  }

  private cargar(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cerrarHojas();
    this.blob = null;
    this.abierta.set(false);
    this.carpeta.set(null);
    this.error.set(null);
    this.api.get(id, this.anio, this.mes).subscribe({
      next: c => this.carpeta.set(c),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la carpeta.')),
    });
  }

  nombreDelMes(m: number): string {
    return MESES[m - 1] ?? '';
  }

  descargar(): void {
    const id = this.clienteId();
    const c = this.carpeta();
    if (!id || !c || this.bajando()) {
      return;
    }
    if (this.blob) {
      this.guardar(this.blob, c);
      return;
    }
    this.bajando.set(true);
    this.error.set(null);
    this.api.pdf(id, c.anio, c.mes).subscribe({
      next: blob => {
        this.bajando.set(false);
        this.blob = blob;
        this.guardar(blob, c);
      },
      error: e => {
        this.bajando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo armar la carpeta.'));
      },
    });
  }

  private guardar(blob: Blob, c: CarpetaDelMesDto): void {
    const url = URL.createObjectURL(blob);
    const enlace = document.createElement('a');
    enlace.href = url;
    enlace.download = `Carpeta ${c.cliente} ${c.anio}-${String(c.mes).padStart(2, '0')}.pdf`;
    enlace.click();
    setTimeout(() => URL.revokeObjectURL(url), 10_000);
  }

  /** Arma la carpeta, la abre en el navegador y enseña la portada en la hoja de las argollas. */
  async hojear(): Promise<void> {
    const id = this.clienteId();
    const c = this.carpeta();
    if (!id || !c || this.cargandoHojas()) {
      return;
    }
    this.abierta.set(true);
    this.cargandoHojas.set(true);
    this.error.set(null);
    try {
      if (!this.blob) {
        this.blob = await new Promise<Blob>((ok, mal) => this.api.pdf(id, c.anio, c.mes).subscribe({ next: ok, error: mal }));
      }
      const pdfjs = await import('pdfjs-dist');
      pdfjs.GlobalWorkerOptions.workerSrc = await urlDelTrabajador();
      void this.pdf?.destroy();
      this.pdf = await pdfjs.getDocument({ data: new Uint8Array(await this.blob.arrayBuffer()) }).promise;
      const meta = await this.pdf.getMetadata();
      this.secciones.set(seccionesDe((meta.info as { Keywords?: string }).Keywords));
      this.totalDeHojas.set(this.pdf.numPages);
      this.hojeando.set(true);
      this.hoja.set(1);
      this.seccion.set(null);
      await this.pintar(1, this.lienzo()?.nativeElement);
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se pudo abrir la carpeta para hojearla. Puedes descargarla.'));
      this.hojeando.set(false);
    } finally {
      this.cargandoHojas.set(false);
    }
  }

  cerrarHojas(): void {
    this.hojeando.set(false);
    this.volteando.set(null);
    this.grande.set(false);
  }

  /** Voltea a la hoja n: hacia adelante la hoja de encima gira sobre las argollas; hacia atrás regresa. */
  async ir(n: number): Promise<void> {
    const total = this.totalDeHojas();
    if (!this.pdf || this.volteando() || n < 1 || n > total || n === this.hoja()) {
      return;
    }
    const lienzo = this.lienzo()?.nativeElement;
    const volteo = this.volteo()?.nativeElement;
    if (!lienzo || !volteo) {
      return;
    }
    const adelante = n > this.hoja();
    if (adelante) {
      // La hoja de encima (la actual) se copia a la que gira; debajo ya está la nueva.
      volteo.width = lienzo.width;
      volteo.height = lienzo.height;
      volteo.getContext('2d')?.drawImage(lienzo, 0, 0);
      this.volteando.set('adelante');
      await this.pintar(n, lienzo);
    } else {
      // La anterior regresa girando encima de la actual.
      await this.pintar(n, volteo);
      this.volteando.set('atras');
    }
    this.hoja.set(n);
    this.seccion.set(seccionDeLaHoja(this.secciones(), n));
    await new Promise(r => setTimeout(r, 650));
    if (!adelante) {
      await this.pintar(n, lienzo);
    }
    this.volteando.set(null);
  }

  irASeccion(clave: string): void {
    const n = this.secciones()[clave];
    if (n) {
      void this.ir(n);
    }
  }

  tocar(e: PointerEvent): void {
    this.tocadoX = e.clientX;
  }

  soltar(e: PointerEvent): void {
    if (this.tocadoX === null) {
      return;
    }
    const dx = e.clientX - this.tocadoX;
    this.tocadoX = null;
    if (Math.abs(dx) > 40) {
      void this.ir(this.hoja() + (dx < 0 ? 1 : -1));
    }
  }

  tecla(e: KeyboardEvent): void {
    if (!this.hojeando()) {
      return;
    }
    if (e.key === 'ArrowRight' || e.key === 'PageDown') {
      e.preventDefault();
      void this.ir(this.hoja() + 1);
    } else if (e.key === 'ArrowLeft' || e.key === 'PageUp') {
      e.preventDefault();
      void this.ir(this.hoja() - 1);
    }
  }

  async verGrande(): Promise<void> {
    this.grande.set(!this.grande());
    await new Promise(r => setTimeout(r, 950));       // espera a que la carpeta crezca para pintar con más detalle
    await this.pintar(this.hoja(), this.lienzo()?.nativeElement);
  }

  /** Pinta la hoja n del PDF en el lienzo, al ancho de la hoja de la carpeta (y a la densidad de la pantalla). */
  private async pintar(n: number, lienzo: HTMLCanvasElement | undefined): Promise<void> {
    if (!this.pdf || !lienzo) {
      return;
    }
    const pagina = await this.pdf.getPage(n);
    const base = pagina.getViewport({ scale: 1 });
    const caja = lienzo.parentElement?.getBoundingClientRect();
    const escala = Math.min((caja?.width || 400) / base.width, (caja?.height || 520) / base.height) * Math.min(window.devicePixelRatio || 1, 2);
    const vista = pagina.getViewport({ scale: escala });
    lienzo.width = Math.floor(vista.width);
    lienzo.height = Math.floor(vista.height);
    const ctx = lienzo.getContext('2d');
    if (ctx) {
      await pagina.render({ canvasContext: ctx, viewport: vista }).promise;
    }
  }
}
