import { CurrencyPipe, DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ConcentradoService, CuentaContableDto, RubroContableDto, FacturaExplicadaDto, MovimientoDeCuentaDto, PataDelSoporteDto, PolizaDetalladaDto, SoporteDePolizaDto } from '../concentrado/concentrado.service';
import { DocumentosService } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mesPorOmision } from '../concentrado/concentrado';
import { MESES } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { AcercaDelNegocioComponent } from '../acerca-del-negocio/acerca-del-negocio.component';
import { LoQueCuentaComponent } from '../lo-que-cuenta/lo-que-cuenta.component';
import { EntesComponent } from '../entes/entes.component';
import { ContratosComponent } from '../personal/contratos.component';
import { PersonalComponent } from '../personal/personal.component';
import { ContribuyenteComponent } from '../contribuyente/contribuyente.component';
import { EstablecimientosComponent } from '../establecimientos/establecimientos.component';
import { TEMAS_DE_PESTANA } from '../lo-que-cuenta/temas';
import { ArrendadorDeclaradoDto, ArrendamientosDto, BalanceGeneralDto, DeclaracionDeRentasDto, BancosDelNegocioDto, MapaDeRiesgosDto, PermisosDelNegocioDto, RegistroDePermisoDto, GuardarRegistroDePermisoDto, CambiosEnElCapitalDto, EstadoDeActividadesDto, EstadoDeResultadosDto, FlujosDeEfectivoDto, NotaDto, NotasDto, PendienteDeNotaDto, RenglonDeResultadosDto, ClientesDto, FichaDeClienteDto, FichaDeProveedorDto, InventariosDto, MiNegocioService, PreciosDto, ProveedoresDto, TipoDeEntidadDto, NormaDelBalanceDto, SeccionDelBalanceDto } from './mi-negocio.service';

import { DE_LOS_ESTADOS, DEL_NEGOCIO, Modo, Pestana, encabezadoDe, pestanasDe } from './pestanas';

/** Un paso de la bajada: una cuenta, un proveedor o una factura. */
type Nivel =
  | { tipo: 'cuenta'; nombre: string; cuenta: CuentaContableDto }
  | { tipo: 'proveedor'; nombre: string; ficha: FichaDeProveedorDto; precios?: PreciosDto | null }
  | { tipo: 'cliente'; nombre: string; cliente: FichaDeClienteDto; precios?: PreciosDto | null }
  | { tipo: 'factura'; nombre: string; factura: FacturaExplicadaDto }
  | { tipo: 'seccion'; nombre: string; seccion: SeccionDelBalanceDto }
  | { tipo: 'norma'; nombre: string; norma: NormaDelBalanceDto; grupo: string }
  | { tipo: 'rubro'; nombre: string; rubro: RubroContableDto }
  | { tipo: 'poliza'; nombre: string; poliza: PolizaDetalladaDto; anio: number; mes: number; resaltada: string | null }
  | { tipo: 'soporte'; nombre: string; soporte: SoporteDePolizaDto };

/**
 * «Estados financieros» (antes «Mi negocio»): el balance general vivo (Activo = Pasivo + Capital). Cada rubro se abre en sus cuentas, cada cuenta en
 * quién tiene el saldo y sus pólizas; un proveedor abre su ficha (qué se le compra, crédito o contado, días de pago,
 * antigüedad del saldo, peso en las compras, lista 69-B) y de ahí la factura. Cliente y despacho.
 */
@Component({
  selector: 'app-mi-negocio',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe, DecimalPipe, NgTemplateOutlet, AcercaDelNegocioComponent, LoQueCuentaComponent, EntesComponent, PersonalComponent, ContratosComponent, EstablecimientosComponent, ContribuyenteComponent],
  templateUrl: './mi-negocio.component.html',
  styleUrls: ['./mi-negocio.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MiNegocioComponent implements OnInit {
  private readonly api = inject(MiNegocioService);
  private readonly concentrado = inject(ConcentradoService);
  private readonly documentos = inject(DocumentosService);
  /** Cuántas pantallas se regresan de un jalón (las migas): el «atrás» del navegador que provoca no quita otra. */
  private saltando = 0;
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES;
  readonly anios = Array.from({ length: 4 }, (_, i) => new Date().getFullYear() - i);
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  anio = mesPorOmision(new Date()).anio;
  mes = mesPorOmision(new Date()).mes;

  readonly modo: Modo = this.ruta.snapshot.data['modo'] === 'negocio' ? 'negocio' : 'estados';
  readonly pestana = signal<Pestana>(this.modo === 'negocio' ? 'entes' : 'balance');
  /** La pestaña de «Mi negocio» que tiene su propio «Platícame de…» (proveedores, clientes, inventarios, bancos, rentas). */
  readonly temaDeLaPestana = computed(() => (TEMAS_DE_PESTANA[this.pestana()] ? this.pestana() : null));
  /** Si es no lucrativa (decide qué estados se enseñan); null mientras se pregunta. */
  readonly tipo = signal<TipoDeEntidadDto | null>(null);
  readonly pestanas = computed(() => pestanasDe(this.modo, this.tipo()?.esNoLucrativa ?? null));
  /** Para el encabezado formal: el nombre del cliente elegido. */
  readonly nombreDelCliente = computed(() => this.clientes()?.find(c => c.id === this.clienteId())?.nombre ?? '');

  /** El encabezado formal del estado que se ve (quién, qué estado, fecha o periodo). */
  encabezado(): { titulo: string; periodo: string } | null {
    const p = this.pestana();
    const desde = p === 'flujos' ? this.flujos()?.desde : p === 'capital' ? this.capital()?.desde : p === 'actividades' ? this.actividades()?.desde : null;
    return encabezadoDe(p, this.anio, this.mes, desde);
  }
  readonly balance = signal<BalanceGeneralDto | null>(null);
  readonly resultados = signal<EstadoDeResultadosDto | null>(null);
  readonly flujos = signal<FlujosDeEfectivoDto | null>(null);
  readonly capital = signal<CambiosEnElCapitalDto | null>(null);
  readonly notas = signal<NotasDto | null>(null);
  readonly actividades = signal<EstadoDeActividadesDto | null>(null);
  /** Las restricciones del patrimonio mientras se editan (cuentas separadas por coma). */
  readonly restringiendo = signal(false);
  restr = { temporales: '', permanentes: '', deProgramas: '', nota: '' };
  readonly proveedores = signal<ProveedoresDto | null>(null);
  readonly precios = signal<PreciosDto | null>(null);
  readonly clientesDelNegocio = signal<ClientesDto | null>(null);
  readonly bancos = signal<BancosDelNegocioDto | null>(null);
  readonly riesgos = signal<MapaDeRiesgosDto | null>(null);
  readonly permisos = signal<PermisosDelNegocioDto | null>(null);
  /** El giro y municipio que se eligieron en «Permisos» (vacío: los del perfil). */
  giroDePermisos = '';
  municipioDePermisos = '';
  /** El permiso que se está capturando en el calendario (null: ninguno). */
  readonly registro = signal<GuardarRegistroDePermisoDto | null>(null);
  archivoDelPermiso: File | null = null;
  readonly guardandoPermiso = signal(false);

  /** Guarda el giro y el municipio elegidos para que el calendario y los avisos usen esos. */
  elegirGiroYMunicipio(): void {
    const id = this.clienteId();
    if (!id) return;
    this.api.elegirGiroYMunicipio(id, this.giroDePermisos || null, this.municipioDePermisos || null)
      .subscribe({ next: x => this.permisos.set(x), error: e => this.error.set(mensajeDeError(e, 'No se pudo guardar.')) });
  }

  nuevoRegistro(clave = 'M-FUNC'): void {
    this.registro.set({ clave, nombre: null, folio: null, emitido: null, vence: null, nota: null, atendida: false });
    this.archivoDelPermiso = null;
  }

  editarRegistro(r: RegistroDePermisoDto): void {
    this.registro.set({ id: r.id, clave: r.clave, nombre: r.nombre, folio: r.folio, emitido: r.emitido, vence: r.vence, documentoId: r.documentoId, nota: r.nota, atendida: r.atendida });
    this.archivoDelPermiso = null;
  }

  elegirArchivoDelPermiso(evento: Event): void {
    this.archivoDelPermiso = (evento.target as HTMLInputElement).files?.[0] ?? null;
  }

  /** Sube la foto o el PDF a la bóveda (si hay) y guarda el registro. */
  guardarRegistro(): void {
    const id = this.clienteId();
    const r = this.registro();
    if (!id || !r) return;
    this.guardandoPermiso.set(true);
    const guardar = (documentoId?: string | null) =>
      this.api.guardarRegistroDePermiso(id, { ...r, documentoId: documentoId ?? r.documentoId ?? null }).subscribe({
        next: x => { this.permisos.set(x); this.registro.set(null); this.guardandoPermiso.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudo guardar.')); this.guardandoPermiso.set(false); },
      });
    if (this.archivoDelPermiso) {
      this.documentos.subir(id, TipoDeDocumento.Otro, this.archivoDelPermiso).subscribe({
        next: s => guardar(s.documento.id),
        error: e => { this.error.set(mensajeDeError(e, 'No se pudo subir el documento.')); this.guardandoPermiso.set(false); },
      });
    } else {
      guardar();
    }
  }

  confirmarRegistro(r: RegistroDePermisoDto): void {
    const id = this.clienteId();
    if (!id) return;
    this.api.confirmarRegistroDePermiso(id, r.id).subscribe({ next: x => this.permisos.set(x), error: e => this.error.set(mensajeDeError(e, 'No se pudo confirmar.')) });
  }

  quitarRegistro(r: RegistroDePermisoDto): void {
    const id = this.clienteId();
    if (!id) return;
    this.api.quitarRegistroDePermiso(id, r.id).subscribe({ next: x => this.permisos.set(x), error: e => this.error.set(mensajeDeError(e, 'No se pudo quitar.')) });
  }

  /** Lo que se guardó al marcar un cliente como gobierno (para el aviso en la ficha). */
  readonly gobiernoGuardado = signal<string | null>(null);

  marcarGobierno(rfc: string, nivel: string): void {
    const id = this.clienteId();
    if (!id) return;
    this.api.marcarGobierno(id, this.anio, this.mes, rfc, nivel).subscribe({
      next: c => { this.clientesDelNegocio.set(c); this.gobiernoGuardado.set(nivel === '' ? 'Listo: vuelve a lo que diga el nombre.' : nivel === 'no' ? 'Listo: no es gobierno.' : 'Listo: es gobierno (' + nivel + ').'); },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo guardar.')),
    });
  }

  registroDe(pm: PermisosDelNegocioDto, clave: string): RegistroDePermisoDto | undefined {
    return pm.registros.find(r => r.clave === clave);
  }
  readonly inventarios = signal<InventariosDto | null>(null);
  readonly rentas = signal<ArrendamientosDto | null>(null);
  /** Lo que el negocio dice de sus rentas, mientras lo edita. */
  readonly declarando = signal(false);
  readonly guardando = signal(false);
  decl: DeclaracionDeRentasDto = { arrendadores: [], cuentas: [] };
  nuevo: ArrendadorDeclaradoDto = { rfc: '' };
  cuentasTexto = '';
  /** El punto «por completar» de las notas que se está escribiendo (su clave) y su borrador. */
  readonly editandoNota = signal<string | null>(null);
  borradorNota = '';
  /** Para las barras del inventario: el mes con más entradas o salidas es el 100 %. */
  readonly maximoDelInventario = computed(() => Math.max(1, ...(this.inventarios()?.porMes ?? []).map(m => Math.max(m.entradas, m.salidas))));
  /** Para las barras del flujo: el mes con más entradas o salidas es el 100 %. */
  readonly maximoDelFlujo = computed(() => Math.max(1, ...(this.bancos()?.porMes ?? []).map(m => Math.max(m.entradas, m.salidas))));
  /** El crédito que el cliente quiere probar en «¿Cuánto crédito aguantas?» (todo se calcula aquí, nada se guarda). */
  credito = { monto: null as number | null, tasa: null as number | null, plazo: 36, otros: 0, dscr: 1.25 };

  /** Pago mensual fijo de un crédito (pagos iguales). */
  pagoMensual(monto: number, tasaAnual: number, meses: number): number {
    if (!(meses > 0) || !(monto > 0)) return 0;
    const i = tasaAnual / 100 / 12;
    return i === 0 ? monto / meses : (monto * i) / (1 - Math.pow(1 + i, -meses));
  }

  /** Lo que se podría pedir si el pago no debe pasar de lo que deja la operación ÷ la cobertura, menos lo que ya se paga. */
  montoMaximo(utilidad: number): number {
    const c = this.credito;
    const pago = utilidad / (c.dscr > 0 ? c.dscr : 1.25) - (c.otros || 0);
    if (!(pago > 0) || !(c.plazo > 0) || c.tasa == null) return 0;
    const i = c.tasa / 100 / 12;
    return i === 0 ? pago * c.plazo : (pago * (1 - Math.pow(1 + i, -c.plazo))) / i;
  }

  /** Cobertura (DSCR) con el crédito que se está probando: utilidad de operación ÷ todo lo que se pagaría al mes. */
  cobertura(utilidad: number): number | null {
    const c = this.credito;
    const pago = this.pagoMensual(c.monto ?? 0, c.tasa ?? 0, c.plazo) + (c.otros || 0);
    return pago > 0 ? utilidad / pago : null;
  }

  readonly lado = signal<'compras' | 'ventas'>('compras');
  readonly niveles = signal<Nivel[]>([]);
  readonly nivel = computed(() => this.niveles().at(-1) ?? null);
  readonly abiertos = signal<Set<string>>(new Set());
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);

  /** Para las barras: el mes con más compras o pagos es el 100 %. */
  readonly maximoDelMes = computed(() => {
    const n = this.nivel();
    const meses = n?.tipo === 'proveedor' ? n.ficha.porMes : n?.tipo === 'cliente' ? n.cliente.porMes : [];
    return Math.max(1, ...meses.map(m => Math.max(m.compras, m.pagos)));
  });

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    const anio = Number(q.get('anio'));
    const mes = Number(q.get('mes'));
    if (anio > 2000 && mes >= 1 && mes <= 12) {
      this.anio = anio;
      this.mes = mes;
    }
    const vista = q.get('vista');
    const posibles = this.modo === 'negocio' ? DEL_NEGOCIO : DE_LOS_ESTADOS;
    const pedida = posibles.find(p => p.clave === vista);
    if (pedida) {
      this.pestana.set(pedida.clave);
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
    if (this.modo === 'negocio') {
      this.cargar();
      return;
    }
    // Primero si es lucrativa o no: de eso depende qué estados se enseñan.
    this.tipo.set(null);
    this.api.tipoDeEntidad(id).subscribe({
      next: t => {
        this.tipo.set(t);
        if (!this.pestanas().some(p => p.clave === this.pestana())) {
          this.pestana.set('balance');
          void this.router.navigate([], { queryParams: { vista: null }, queryParamsHandling: 'merge', replaceUrl: true });
        }
        this.cargar();
      },
      error: () => {
        this.tipo.set({ esNoLucrativa: false, porque: '' });
        this.cargar();
      },
    });
  }

  /** El nombre de una pestaña, para las migas. */
  etiquetaDe(p: Pestana): string {
    return [...DE_LOS_ESTADOS, ...DEL_NEGOCIO].find(x => x.clave === p)?.etiqueta ?? '';
  }

  cambiarMes(): void {
    void this.router.navigate([], { queryParams: { anio: this.anio, mes: this.mes }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  /** De «Entes» a «Contratos» o «Personal» con el RFC ya filtrado; null al entrar por la pestaña. */
  readonly rfcDeContratos = signal<string | null>(null);

  verContratosDe(rfc: string): void {
    this.cambiarPestana('contratos');
    this.rfcDeContratos.set(rfc);
  }

  verPersonalDe(rfc: string): void {
    this.cambiarPestana('personal');
    this.rfcDeContratos.set(rfc);
  }

  cambiarPestana(p: Pestana): void {
    this.rfcDeContratos.set(null);
    this.pestana.set(p);
    this.niveles.set([]);   // sin tocar el historial: el router cambia la URL aquí mismo
    void this.router.navigate([], { queryParams: { vista: p }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.niveles.set([]);
    this.error.set(null);
    this.cargando.set(true);
    const listo = () => this.cargando.set(false);
    const fallo = (e: unknown) => {
      this.error.set(mensajeDeError(e, 'No se pudo cargar la información.'));
      listo();
    };
    if (this.pestana() === 'platica' || this.pestana() === 'entes' || this.pestana() === 'personal' || this.pestana() === 'contratos' || this.pestana() === 'establecimientos' || this.pestana() === 'contribuyente') {
      listo();
    } else if (this.pestana() === 'balance') {
      this.api.balance(id, this.anio, this.mes).subscribe({ next: b => { this.balance.set(b); listo(); }, error: fallo });
    } else if (this.pestana() === 'notas' || this.pestana() === 'paquete') {
      this.api.notas(id, this.anio, this.mes).subscribe({ next: n => { this.notas.set(n); listo(); }, error: fallo });
    } else if (this.pestana() === 'actividades') {
      this.api.actividades(id, this.anio, this.mes).subscribe({ next: a => { this.actividades.set(a); listo(); }, error: fallo });
    } else if (this.pestana() === 'capital') {
      this.api.capital(id, this.anio, this.mes).subscribe({ next: k => { this.capital.set(k); listo(); }, error: fallo });
    } else if (this.pestana() === 'flujos') {
      this.api.flujos(id, this.anio, this.mes).subscribe({ next: f => { this.flujos.set(f); listo(); }, error: fallo });
    } else if (this.pestana() === 'resultados') {
      this.api.resultados(id, this.anio, this.mes).subscribe({ next: r => { this.resultados.set(r); listo(); }, error: fallo });
    } else if (this.pestana() === 'precios') {
      this.api.precios(id, this.anio, this.mes, null, this.lado()).subscribe({ next: p => { this.precios.set(p); listo(); }, error: fallo });
    } else if (this.pestana() === 'permisos') {
      this.api.permisos(id, this.giroDePermisos, this.municipioDePermisos).subscribe({ next: x => { this.permisos.set(x); listo(); }, error: fallo });
    } else if (this.pestana() === 'riesgos') {
      this.api.riesgos(id, this.anio, this.mes).subscribe({ next: x => { this.riesgos.set(x); listo(); }, error: fallo });
    } else if (this.pestana() === 'bancos') {
      this.api.bancos(id, this.anio, this.mes).subscribe({ next: x => { this.bancos.set(x); listo(); }, error: fallo });
    } else if (this.pestana() === 'rentas') {
      this.api.arrendamientos(id, this.anio, this.mes).subscribe({ next: x => { this.rentas.set(x); listo(); }, error: fallo });
    } else if (this.pestana() === 'inventarios') {
      this.api.inventarios(id, this.anio, this.mes).subscribe({ next: x => { this.inventarios.set(x); listo(); }, error: fallo });
    } else if (this.pestana() === 'clientes') {
      this.api.clientes(id, this.anio, this.mes).subscribe({ next: c => { this.clientesDelNegocio.set(c); listo(); }, error: fallo });
    } else {
      this.api.proveedores(id, this.anio, this.mes).subscribe({ next: p => { this.proveedores.set(p); listo(); }, error: fallo });
    }
  }

  /** Abre el formulario con lo declarado; con un arrendador detectado, lo trae listo para ponerle local o relación. */
  declarar(rfc?: string, nombre?: string): void {
    const d = this.rentas()?.declaracion ?? { arrendadores: [], cuentas: [] };
    this.decl = { sinRenta: d.sinRenta ?? null, nota: d.nota ?? null, arrendadores: d.arrendadores.map(a => ({ ...a })), cuentas: [...d.cuentas] };
    this.cuentasTexto = d.cuentas.join(', ');
    const previo = rfc ? this.decl.arrendadores.find(a => a.rfc === rfc) : undefined;
    this.nuevo = previo ? { ...previo } : { rfc: rfc ?? '', nombre: nombre ?? null, local: null, relacion: null };
    this.declarando.set(true);
  }

  agregarArrendador(): void {
    const rfc = this.nuevo.rfc.trim().toUpperCase();
    if (!rfc) {
      return;
    }
    this.decl.arrendadores = [...this.decl.arrendadores.filter(a => a.rfc !== rfc), { ...this.nuevo, rfc, relacion: this.nuevo.relacion || null }];
    this.nuevo = { rfc: '' };
  }

  quitarArrendador(rfc: string): void {
    this.decl.arrendadores = this.decl.arrendadores.filter(a => a.rfc !== rfc);
  }

  guardarRentas(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    if (this.nuevo.rfc.trim()) {
      this.agregarArrendador();
    }
    const cuerpo: DeclaracionDeRentasDto = {
      ...this.decl,
      sinRenta: this.decl.sinRenta || null,
      cuentas: this.cuentasTexto.split(/[,;\s]+/).map(c => c.trim()).filter(c => c.length > 0),
    };
    this.guardando.set(true);
    this.api.guardarRentas(id, cuerpo).subscribe({
      next: () => {
        this.guardando.set(false);
        this.declarando.set(false);
        this.cargar();
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    });
  }

  readonly bajando = signal<'pdf' | 'word' | null>(null);

  descargarPaquete(formato: 'pdf' | 'word'): void {
    const id = this.clienteId();
    if (!id || this.bajando()) {
      return;
    }
    this.bajando.set(formato);
    this.api.paquete(id, this.anio, this.mes, formato).subscribe({
      next: blob => {
        this.bajando.set(null);
        const url = URL.createObjectURL(blob);
        const enlace = document.createElement('a');
        enlace.href = url;
        enlace.download = `Estados financieros ${this.anio}-${String(this.mes).padStart(2, '0')}.${formato === 'pdf' ? 'pdf' : 'docx'}`;
        enlace.click();
        setTimeout(() => URL.revokeObjectURL(url), 10_000);
      },
      error: e => {
        this.bajando.set(null);
        this.error.set(mensajeDeError(e, 'No se pudo armar el archivo.'));
      },
    });
  }

  restringir(): void {
    const r = this.actividades()?.restricciones;
    this.restr = {
      temporales: (r?.temporales ?? []).join(', '), permanentes: (r?.permanentes ?? []).join(', '),
      deProgramas: (r?.deProgramas ?? []).join(', '), nota: r?.nota ?? '',
    };
    this.restringiendo.set(true);
  }

  guardarRestricciones(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    const lista = (s: string) => s.split(/[,;\s]+/).map(c => c.trim()).filter(c => c.length > 0);
    this.guardando.set(true);
    this.api.guardarRestricciones(id, {
      temporales: lista(this.restr.temporales), permanentes: lista(this.restr.permanentes), deProgramas: lista(this.restr.deProgramas),
      nota: this.restr.nota.trim() || null,
    }).subscribe({
      next: () => {
        this.guardando.set(false);
        this.restringiendo.set(false);
        this.cargar();
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    });
  }

  escritos(x: NotaDto): PendienteDeNotaDto[] {
    return x.porCompletar.filter(p => !!p.texto);
  }

  faltantes(x: NotaDto): PendienteDeNotaDto[] {
    return x.porCompletar.filter(p => !p.texto);
  }

  escribirNota(p: PendienteDeNotaDto): void {
    this.borradorNota = p.texto ?? '';
    this.editandoNota.set(p.clave);
  }

  guardarNota(clave: string): void {
    const id = this.clienteId();
    const n = this.notas();
    if (!id || !n) {
      return;
    }
    this.guardando.set(true);
    this.api.guardarTextoDeNota(id, { anio: n.anio, clave, texto: this.borradorNota }).subscribe({
      next: () => {
        this.guardando.set(false);
        this.editandoNota.set(null);
        this.cargar();
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    });
  }

  textoDeRelacion(r: string | null | undefined): string {
    return r === 'socio' ? 'socio o participa en tu negocio' : r === 'grupo' ? 'empresa de tu grupo' : r === 'familiar' ? 'familiar' : '';
  }

  alternar(clave: string): void {
    const s = new Set(this.abiertos());
    if (s.has(clave)) {
      s.delete(clave);
    } else {
      s.add(clave);
    }
    this.abiertos.set(s);
  }

  abrirCuenta(clave: string): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cargando.set(true);
    this.concentrado.cuenta(id, this.anio, this.mes, clave).subscribe({
      next: c => this.empujar({ tipo: 'cuenta', nombre: `${c.clave} · ${c.nombre}`, cuenta: c }),
      error: e => this.fallo(e, 'No se pudo abrir la cuenta.'),
    });
  }

  cambiarLado(l: 'compras' | 'ventas'): void {
    this.lado.set(l);
    this.cargar();
  }

  /** Un saldo de clientes (105) abre la ficha del cliente. */
  esDeCliente(cuenta: string): boolean {
    return cuenta.startsWith('105');
  }

  abrirCliente(rfc: string): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cargando.set(true);
    this.api.cliente(id, this.anio, this.mes, rfc).subscribe({
      next: c => {
        this.empujar({ tipo: 'cliente', nombre: c.nombre, cliente: c, precios: null });
        this.api.precios(id, this.anio, this.mes, rfc, 'ventas').subscribe({
          next: p => this.niveles.set(this.niveles().map(n => (n.tipo === 'cliente' && n.cliente.rfc === c.rfc ? { ...n, precios: p } : n))),
          error: () => undefined,
        });
      },
      error: e => this.fallo(e, 'No hay ventas ni saldo de este cliente en el periodo.'),
    });
  }

  /** Un saldo de proveedores (201) o de anticipos a proveedores (120) abre la ficha del proveedor. */
  esDeProveedor(cuenta: string): boolean {
    return cuenta.startsWith('201') || cuenta.startsWith('120');
  }

  abrirProveedor(rfc: string): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cargando.set(true);
    this.api.proveedor(id, this.anio, this.mes, rfc).subscribe({
      next: f => {
        this.empujar({ tipo: 'proveedor', nombre: f.nombre, ficha: f, precios: null });
        // Los precios de lo que se le compra llegan después: no detienen la ficha
        this.api.precios(id, this.anio, this.mes, rfc).subscribe({
          next: p => this.niveles.set(this.niveles().map(n => (n.tipo === 'proveedor' && n.ficha.rfc === f.rfc ? { ...n, precios: p } : n))),
          error: () => undefined,
        });
      },
      error: e => this.fallo(e, 'No hay compras ni saldo de este proveedor en el periodo.'),
    });
  }

  /** La factura con su porqué fiscal; se busca en el mes de la póliza. */
  abrirFactura(uuid: string | null | undefined, fecha: string): void {
    const id = this.clienteId();
    if (!id || !uuid) {
      return;
    }
    const [a, m] = fecha.split('-').map(Number);
    this.cargando.set(true);
    this.concentrado.factura(id, a || this.anio, m || this.mes, uuid).subscribe({
      next: f => this.empujar({ tipo: 'factura', nombre: 'Factura', factura: f }),
      error: e => this.fallo(e, 'Esa factura no está en el cálculo del mes; búscala en Mi información por su UUID.'),
    });
  }

  /** Si la nota trae columna del periodo anterior. */
  conAnterior(n: NotaDto): boolean {
    return n.tabla.some(t => t.anterior !== null && t.anterior !== undefined);
  }

  volverA(i: number): void {
    this.regresarA(i);
  }

  /** Las NIF de un renglón del estado de resultados, sin repetir: «D-1», «C-4, D-2». */
  normasDe(r: RenglonDeResultadosDto): string {
    const claves = r.normas.flatMap(n => [n.clave, ...n.tambienAplica]).filter(c => c !== 'otras');
    return [...new Set(claves)].join(', ');
  }

  nombreDelMes(m: number): string {
    return MESES[m - 1]?.toLowerCase() ?? '';
  }

  anchoDelFlujo(importe: number): number {
    return Math.round((importe / this.maximoDelFlujo()) * 100);
  }

  anchoDelInventario(importe: number): number {
    return Math.round((importe / this.maximoDelInventario()) * 100);
  }

  /** Para la barra de un mes: % del mes con más movimiento. */
  ancho(importe: number): number {
    return Math.round((importe / this.maximoDelMes()) * 100);
  }

  textoDeReferencia(c: string): string {
    return c === 'arriba' ? 'pagas más que 3 de cada 4 clientes' : c === 'abajo' ? 'pagas menos que 3 de cada 4 clientes' : 'pagas como la mayoría';
  }

  etiquetaDeDependencia(nivel: string): string {
    return nivel === 'alta' ? 'ig-etiqueta-alerta' : nivel === 'moderada' ? 'ig-etiqueta-acento' : 'ig-etiqueta-exito';
  }

  etiquetaDe69B(nivel: string | null | undefined): string {
    return nivel === 'grave' ? 'ig-etiqueta-error' : nivel === 'alerta' ? 'ig-etiqueta-alerta' : 'ig-etiqueta-tinta';
  }

  /** Como en una app: la pantalla nueva entra desde la derecha y el «atrás» del celular o del navegador la quita. */
  private empujar(n: Nivel): void {
    this.niveles.set([...this.niveles(), n]);
    this.cargando.set(false);
    history.pushState({ mnNivel: this.niveles().length }, '');
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  @HostListener('window:popstate')
  alRegresar(): void {
    if (this.saltando > 0) {
      this.saltando = 0;
      return;
    }
    if (this.niveles().length) {
      this.niveles.set(this.niveles().slice(0, -1));
    }
  }

  /** Regresa a una pantalla del camino (-1 = la de arriba de todo), quitando también las entradas del historial. */
  private regresarA(i: number): void {
    const quitar = this.niveles().length - (i + 1);
    if (quitar <= 0) {
      return;
    }
    this.niveles.set(this.niveles().slice(0, i + 1));
    this.saltando = 1;
    history.go(-quitar);
  }

  // ------------------------------------------------ bajar por el balance hasta el soporte de la póliza

  abrirSeccion(clave: string): void {
    const s = this.balance()?.secciones.find(x => x.clave === clave);
    if (s) {
      this.empujar({ tipo: 'seccion', nombre: s.nombre, seccion: s });
    }
  }

  abrirNorma(n: NormaDelBalanceDto, grupo: string): void {
    this.empujar({ tipo: 'norma', nombre: n.clave === 'otras' ? n.nombre : `NIF ${n.clave}`, norma: n, grupo });
  }

  abrirRubro(r: RubroContableDto): void {
    if (r.virtual) {
      return;
    }
    if (r.cuentas.length === 1 && r.cuentas[0].clave === r.clave) {
      this.abrirCuenta(r.clave);       // un rubro de una sola cuenta: directo a su auxiliar
      return;
    }
    this.empujar({ tipo: 'rubro', nombre: r.nombre, rubro: r });
  }

  /** Un movimiento del auxiliar abre su póliza completa, con el renglón de esa cuenta resaltado. */
  abrirPoliza(m: MovimientoDeCuentaDto): void {
    const id = this.clienteId();
    const [a, me] = m.fecha.split('-').map(Number);
    if (!id || !a || !me) {
      return;
    }
    this.cargando.set(true);
    this.concentrado.poliza(id, a, me, m.poliza).subscribe({
      next: p => this.empujar({ tipo: 'poliza', nombre: `Póliza ${p.poliza}`, poliza: p, anio: a, mes: me, resaltada: m.cuenta }),
      error: e => this.fallo(e, 'No se pudo abrir la póliza.'),
    });
  }

  verSoporte(p: PolizaDetalladaDto, anio: number, mes: number): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cargando.set(true);
    this.concentrado.soporteDePoliza(id, anio, mes, p.poliza).subscribe({
      next: s => this.empujar({ tipo: 'soporte', nombre: 'Soporte', soporte: s }),
      error: e => this.fallo(e, 'No se pudo traer el soporte de la póliza.'),
    });
  }

  /** Abre el archivo de una pata (factura, comprobante, ticket) en otra pestaña. */
  verArchivo(p: PataDelSoporteDto): void {
    const id = this.clienteId();
    if (!id || !p.documentoId) {
      return;
    }
    const ventana = window.open('', '_blank');
    this.documentos.descargar(id, p.documentoId).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob.type ? blob : new Blob([blob], { type: p.tipoMime || 'application/octet-stream' }));
        if (ventana) {
          ventana.location.href = url;
        } else {
          window.location.href = url;
        }
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: e => {
        ventana?.close();
        this.fallo(e, 'No se pudo abrir el archivo.');
      },
    });
  }

  /** El nombre de la sección del balance para la tarjeta («activo» → la sección). */
  seccionDe(clave: string): SeccionDelBalanceDto | undefined {
    return this.balance()?.secciones.find(s => s.clave === clave);
  }

  private fallo(e: unknown, texto: string): void {
    this.error.set(mensajeDeError(e, texto));
    this.cargando.set(false);
  }
}
