import { PermissionService } from '@abp/ng.core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { DocumentosService, TipoDeDocumento } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { EnteDto, EntesService } from '../entes/entes.service';
import {
  AlertaDeConceptoDto,
  BusquedaDeClaveDto,
  ClaveSugeridaDto,
  ConceptoDto,
  CrearSolicitudDto,
  EstadoDeSolicitud,
  FORMAS_DE_PAGO,
  FacturarService,
  REGIMENES,
  ReceptorDto,
  SolicitudDto,
  SolicitudesDelClienteDto,
  TASAS,
  UNIDADES,
  USOS_CFDI,
} from './facturar.service';
import { OperacionDto, OperacionesService } from '../mi-informacion/operaciones.service';
import { PatasComponent } from '../mi-informacion/patas.component';
import { SELECTOR_DE_CLIENTE_ARRIBA } from '../mi-informacion/selector-de-cliente';

const ESTADOS: Record<EstadoDeSolicitud, { texto: string; clase: string }> = {
  [EstadoDeSolicitud.Pendiente]: { texto: 'Pendiente', clase: 'ig-etiqueta-alerta' },
  [EstadoDeSolicitud.Emitida]: { texto: 'Emitida', clase: 'ig-etiqueta-exito' },
  [EstadoDeSolicitud.Rechazada]: { texto: 'Rechazada', clase: 'ig-etiqueta-error' },
  [EstadoDeSolicitud.Cancelada]: { texto: 'Cancelada', clase: 'ig-etiqueta-tinta' },
};

function redondea(n: number): number {
  return Math.round(n * 100) / 100;
}

/**
 * Pedir factura: el cliente captura a quién y qué facturar (o sube la constancia del receptor para llenar sus datos) y
 * el despacho la timbra y deja el XML y el PDF en la bóveda, o la rechaza diciendo por qué. La pantalla calcula
 * subtotal, IVA y total para enseñarlos, pero los que valen son los que calcula el servidor.
 */
@Component({
  selector: 'app-facturar',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe, PatasComponent],
  templateUrl: './facturar.component.html',
  styleUrls: ['./facturar.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FacturarComponent implements OnInit {
  /** Dentro de «Mi información» el selector de cliente está arriba, no aquí. */
  readonly selectorArriba = inject(SELECTOR_DE_CLIENTE_ARRIBA, { optional: true }) ?? false;
  private readonly api = inject(FacturarService);
  private readonly documentos = inject(DocumentosService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly operaciones = inject(OperacionesService);
  private readonly entesApi = inject(EntesService);
  /** Los entes del cliente (Mi negocio): para precargar al receptor y para ofrecer darlo de alta si es nuevo. */
  readonly entes = signal<EnteDto[]>([]);
  /** Receptor recién pedido que no está entre los entes: «¿lo damos de alta?». */
  readonly paraDarDeAlta = signal<ReceptorDto | null>(null);
  /** Código postal del domicilio fiscal del cliente (público en general lo lleva como lugar de expedición). */
  private cpDelCliente: string | null = null;
  /** La solicitud recién enviada, como operación: se pregunta cómo se cobra y su control interno. */
  readonly porAmarrar = signal<OperacionDto | null>(null);
  /** El despacho (ve a todos los clientes): solo él ve la cola y atiende. */
  private readonly esEquipo = inject(PermissionService).getGrantedPolicy('AuxiliarContable.Organizaciones');

  readonly usos = USOS_CFDI;
  readonly formas = FORMAS_DE_PAGO;
  readonly regimenes = REGIMENES;
  /** Las del catálogo corto más las que haya sugerido la búsqueda de clave. */
  unidades: [string, string][] = [...UNIDADES];
  readonly tasas = TASAS;
  readonly estados = ESTADOS;
  readonly Estado = EstadoDeSolicitud;
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly datos = signal<SolicitudesDelClienteDto | null>(null);
  readonly cola = signal<SolicitudDto[] | null>(null);
  readonly error = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);
  readonly ocupado = signal(false);
  readonly pidiendo = signal(false);
  /** La solicitud que el despacho está atendiendo o rechazando. */
  readonly atendiendo = signal<{ id: string; modo: 'atender' | 'rechazar' } | null>(null);

  // formulario de la solicitud
  receptor: ReceptorDto = this.receptorVacio();
  usoCfdi = 'G03';
  formaDePago = '03';
  metodoDePago = 'PUE';
  conceptos: ConceptoDto[] = [this.conceptoVacio()];
  incluyeIva = false;
  nota = '';
  /** Búsqueda de clave abierta: en qué concepto, qué se buscó y qué salió. */
  readonly buscando = signal<{ i: number; texto: string; resultado: BusquedaDeClaveDto | null; cargando: boolean } | null>(null);
  /** Lo que salió al revisar las claves antes de enviar; con alertas, el segundo envío ya no revisa. */
  readonly alertas = signal<AlertaDeConceptoDto[] | null>(null);
  // atender / rechazar
  xml: File | null = null;
  pdf: File | null = null;
  respuesta = '';

  ngOnInit(): void {
    if (this.esEquipo) {
      this.cargarCola();
    }
    const q = this.ruta.snapshot.queryParamMap;
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const elegido = lista.find(c => c.id === q.get('cliente')) ?? (lista.length === 1 ? lista[0] : null);
        this.clienteId.set(elegido?.id ?? null);
        this.cargar();
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string | null): void {
    this.clienteId.set(id);
    this.pidiendo.set(false);
    this.cargar();
  }

  cargar(): void {
    const id = this.clienteId();
    this.datos.set(null);
    this.atendiendo.set(null);
    if (id) {
      void this.router.navigate([], { queryParams: { cliente: id }, replaceUrl: true });
      this.cargarEntes(id);
      this.api.delCliente(id).subscribe({
        next: d => {
          if (id === this.clienteId()) {
            this.datos.set(d);
            if (d.esEquipo) {
              this.cargarCola();
            }
          }
        },
        error: e => this.error.set(mensajeDeError(e, 'No se pudieron cargar las solicitudes.')),
      });
    }
  }

  private cargarCola(): void {
    this.api.pendientes().subscribe({ next: c => this.cola.set(c), error: () => this.cola.set(null) });
  }

  // ---- pedir

  nueva(): void {
    this.receptor = this.receptorVacio();
    this.usoCfdi = 'G03';
    this.formaDePago = '03';
    this.metodoDePago = 'PUE';
    this.conceptos = [this.conceptoVacio()];
    this.incluyeIva = false;
    this.nota = '';
    this.alertas.set(null);
    this.buscando.set(null);
    this.error.set(null);
    this.aviso.set(null);
    this.pidiendo.set(true);
  }

  private cargarEntes(id: string): void {
    const hoy = new Date();
    this.entesApi.lista(id, hoy.getFullYear(), hoy.getMonth() + 1).subscribe({
      next: e => this.entes.set([...e.entes].sort((a, b) => Number(b.papeles.includes('cliente')) - Number(a.papeles.includes('cliente'))
        || a.nombre.localeCompare(b.nombre))),
      error: () => this.entes.set([]),
    });
    this.perfiles.obtener(id).subscribe({
      next: p => { this.cpDelCliente = p.campos.find(c => c.clave === 'codigo_postal')?.valor?.trim() || null; },
      error: () => { this.cpDelCliente = null; },
    });
  }

  /** Precarga al receptor desde un ente (Mi negocio). */
  usarEnte(rfc: string): void {
    const e = this.entes().find(x => x.rfc === rfc);
    if (!e) return;
    this.receptor = { rfc: e.rfc, nombre: e.nombre, codigoPostal: e.codigoPostal ?? '', regimen: e.regimen ?? '' };
    this.aviso.set(e.codigoPostal && e.regimen ? 'Se llenó con los datos del ente: revísalos.'
      : 'Se llenó con lo que hay del ente; falta su código postal o régimen: pídele su constancia.');
  }

  /**
   * Venta a quien no da sus datos (Anexo 20, guía de llenado del CFDI 4.0): RFC genérico XAXX010101000, régimen 616 «Sin
   * obligaciones fiscales», uso S01 «Sin efectos fiscales» y el código postal del lugar de expedición (el del cliente).
   */
  publicoEnGeneral(): void {
    this.receptor = { rfc: 'XAXX010101000', nombre: 'PUBLICO EN GENERAL', codigoPostal: this.cpDelCliente ?? '', regimen: '616' };
    this.usoCfdi = 'S01';
    this.aviso.set('Público en general: RFC XAXX010101000, régimen 616 y uso S01. El despacho decide al timbrar si va como factura global del periodo.'
      + (this.cpDelCliente ? '' : ' Escribe el código postal de tu domicilio fiscal.'));
  }

  /** Da de alta como ente al receptor nuevo (con lo que se capturó o leyó de su constancia). */
  darDeAlta(): void {
    const r = this.paraDarDeAlta();
    const id = this.clienteId();
    if (!r || !id) return;
    this.ocupado.set(true);
    this.entesApi.guardar(id, { rfc: r.rfc, nombre: r.nombre, regimen: r.regimen || null, codigoPostal: r.codigoPostal || null }).subscribe({
      next: e => {
        this.entes.update(l => [...l.filter(x => x.rfc !== e.rfc), e]);
        this.paraDarDeAlta.set(null);
        this.ocupado.set(false);
        this.aviso.set(`${e.nombre} quedó en tus entes (Mi negocio).`);
      },
      error: err => {
        this.error.set(mensajeDeError(err, 'No se pudo dar de alta.'));
        this.ocupado.set(false);
      },
    });
  }

  usarReceptor(rfc: string): void {
    const r = this.datos()?.receptores.find(x => x.rfc === rfc);
    if (r) {
      this.receptor = { ...r };
    }
  }

  async leerConstancia(evento: Event): Promise<void> {
    const archivo = (evento.target as HTMLInputElement).files?.[0];
    const id = this.clienteId();
    if (!archivo || !id) {
      return;
    }
    this.ocupado.set(true);
    this.error.set(null);
    const base64 = await this.base64(archivo);
    this.api.leerConstancia(id, base64).subscribe({
      next: r => {
        this.receptor = { ...r };
        this.ocupado.set(false);
        this.aviso.set('Se llenaron los datos con su constancia: revísalos.');
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo leer la constancia.'));
        this.ocupado.set(false);
      },
    });
  }

  agregarConcepto(): void {
    this.conceptos = [...this.conceptos, this.conceptoVacio()];
  }

  quitarConcepto(i: number): void {
    this.conceptos = this.conceptos.filter((_, j) => j !== i);
  }

  /** El precio sin IVA: si la persona escribió el precio final, se le quita el IVA de su tasa. */
  precioSinIva(c: ConceptoDto): number {
    return this.incluyeIva && c.tasaIva ? redondea(c.precioUnitario / (1 + c.tasaIva)) : c.precioUnitario;
  }

  importe(c: ConceptoDto): number {
    return redondea((c.cantidad || 0) * this.precioSinIva(c));
  }

  ivaDe(c: ConceptoDto): number {
    return c.tasaIva ? redondea(this.importe(c) * c.tasaIva) : 0;
  }

  get subtotal(): number {
    return redondea(this.conceptos.reduce((s, c) => s + this.importe(c), 0));
  }

  get iva(): number {
    return redondea(this.conceptos.reduce((s, c) => s + this.ivaDe(c), 0));
  }

  // ---- clave SAT

  abrirBusqueda(i: number): void {
    this.buscando.set({ i, texto: this.conceptos[i].descripcion ?? '', resultado: null, cargando: false });
    if ((this.conceptos[i].descripcion ?? '').trim().length >= 2) {
      this.buscarClave();
    }
  }

  buscarClave(): void {
    const b = this.buscando();
    const id = this.clienteId();
    if (!b || !id || b.texto.trim().length < 2) {
      return;
    }
    this.buscando.set({ ...b, cargando: true });
    this.api.buscarClave(id, b.texto.trim()).subscribe({
      next: r => this.buscando.set({ ...b, resultado: r, cargando: false }),
      error: e => {
        this.buscando.set({ ...b, cargando: false });
        this.error.set(mensajeDeError(e, 'No se pudo buscar la clave.'));
      },
    });
  }

  usarClave(c: ClaveSugeridaDto): void {
    const b = this.buscando();
    if (!b) {
      return;
    }
    const concepto = this.conceptos[b.i];
    concepto.claveProdServ = c.clave;
    const u = c.unidades[0];
    if (u) {
      if (!this.unidades.some(x => x[0] === u.clave)) {
        this.unidades = [...this.unidades, [u.clave, u.nombre]];
      }
      concepto.claveUnidad = u.clave;
    }
    if (!concepto.descripcion?.trim()) {
      concepto.descripcion = b.texto.trim();
    }
    this.alertas.set(null);
    this.buscando.set(null);
  }

  alertasDe(i: number): AlertaDeConceptoDto[] {
    return (this.alertas() ?? []).filter(a => a.concepto === i);
  }

  pedir(): void {
    const id = this.clienteId();
    if (!id || this.ocupado()) {
      return;
    }
    // Primero se revisa que cada clave cuadre con su descripción y su unidad. Si hay alertas se enseñan y el
    // siguiente envío va tal cual: avisa, no impide.
    if (this.alertas() === null) {
      this.ocupado.set(true);
      this.error.set(null);
      this.api.revisarConceptos(id, this.conceptos.map(c => ({
        claveProdServ: c.claveProdServ ?? '', claveUnidad: c.claveUnidad ?? '', descripcion: c.descripcion ?? '',
      }))).subscribe({
        next: a => {
          this.ocupado.set(false);
          const importantes = a.filter(x => x.nivel !== 'bajo');
          this.alertas.set(a);
          if (importantes.length === 0) {
            this.enviar(id);
          }
        },
        // Si la revisión no responde, no se detiene la solicitud: el despacho revisa al timbrar.
        error: () => {
          this.ocupado.set(false);
          this.alertas.set([]);
          this.enviar(id);
        },
      });
      return;
    }
    this.enviar(id);
  }

  private enviar(id: string): void {
    this.ocupado.set(true);
    this.error.set(null);
    const s: CrearSolicitudDto = {
      receptor: { ...this.receptor, rfc: this.receptor.rfc.trim().toUpperCase() },
      usoCfdi: this.usoCfdi,
      formaDePago: this.metodoDePago === 'PPD' ? '99' : this.formaDePago,
      metodoDePago: this.metodoDePago,
      conceptos: this.conceptos.map(c => ({ ...c, precioUnitario: this.precioSinIva(c) })),
      nota: this.nota.trim() || null,
    };
    this.api.crear(id, s).subscribe({
      next: creada => {
        this.ocupado.set(false);
        this.operaciones.deSolicitud(id, creada.id).subscribe({ next: o => this.porAmarrar.set(o), error: () => undefined });
        const rfc = s.receptor.rfc;
        this.paraDarDeAlta.set(rfc !== 'XAXX010101000' && rfc !== 'XEXX010101000' && !this.entes().some(e => e.rfc === rfc) ? s.receptor : null);
        this.pidiendo.set(false);
        this.alertas.set(null);
        this.aviso.set('Solicitud enviada: el despacho la timbrará y aquí verás el XML y el PDF.');
        this.cargar();
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo enviar la solicitud.'));
        this.ocupado.set(false);
      },
    });
  }

  cancelar(s: SolicitudDto): void {
    this.cambiar(this.api.cancelar(s.organizacionId, s.id), 'No se pudo cancelar.');
  }

  // ---- atender (despacho)

  abrirAtencion(s: SolicitudDto, modo: 'atender' | 'rechazar'): void {
    this.atendiendo.set({ id: s.id, modo });
    this.xml = this.pdf = null;
    this.respuesta = '';
    this.error.set(null);
  }

  elegirArchivo(evento: Event, cual: 'xml' | 'pdf'): void {
    const archivo = (evento.target as HTMLInputElement).files?.[0] ?? null;
    if (cual === 'xml') {
      this.xml = archivo;
    } else {
      this.pdf = archivo;
    }
  }

  atender(s: SolicitudDto): void {
    if (!this.xml || this.ocupado()) {
      return;
    }
    this.ocupado.set(true);
    this.error.set(null);
    // El XML y el PDF van a la bóveda del cliente (el XML se acomoda solo en el mes de su fecha).
    forkJoin([
      this.documentos.subir(s.organizacionId, TipoDeDocumento.Cfdi, this.xml),
      this.pdf ? this.documentos.subir(s.organizacionId, TipoDeDocumento.Otro, this.pdf) : of(null),
    ]).subscribe({
      next: ([x, p]) =>
        this.cambiar(this.api.atender(s.organizacionId, s.id, x.documento.id, p?.documento.id ?? null, this.respuesta.trim() || null),
          'No se pudo marcar como emitida.'),
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudieron subir los archivos.'));
        this.ocupado.set(false);
      },
    });
  }

  rechazar(s: SolicitudDto): void {
    if (!this.respuesta.trim() || this.ocupado()) {
      return;
    }
    this.cambiar(this.api.rechazar(s.organizacionId, s.id, this.respuesta.trim()), 'No se pudo rechazar.');
  }

  irA(s: SolicitudDto): void {
    this.elegir(s.organizacionId);
  }

  nombreDe(lista: [string, string][], clave: string): string {
    return lista.find(x => x[0] === clave)?.[1] ?? clave;
  }

  private cambiar(llamada: ReturnType<FacturarService['cancelar']>, falla: string): void {
    this.ocupado.set(true);
    llamada.subscribe({
      next: () => {
        this.ocupado.set(false);
        this.cargar();
      },
      error: e => {
        this.error.set(mensajeDeError(e, falla));
        this.ocupado.set(false);
      },
    });
  }

  private receptorVacio(): ReceptorDto {
    return { rfc: '', nombre: '', codigoPostal: '', regimen: '' };
  }

  private conceptoVacio(): ConceptoDto {
    return { claveProdServ: '', descripcion: '', cantidad: 1, claveUnidad: 'H87', precioUnitario: 0, tasaIva: 0.16 };
  }

  private base64(archivo: File): Promise<string> {
    return new Promise((resolver, rechazar) => {
      const lector = new FileReader();
      lector.onload = () => resolver(String(lector.result).split(',', 2)[1] ?? '');
      lector.onerror = () => rechazar(lector.error);
      lector.readAsDataURL(archivo);
    });
  }
}
