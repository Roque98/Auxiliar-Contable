import { ConfigStateService, PermissionService } from '@abp/ng.core';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { CarteraService, SemaforoDeCliente } from '../cartera/cartera.service';
import { DocumentosService, MESES } from '../documentos/documentos.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { chatEncendido } from '../shared/chat';
import { POLITICA_DEL_DESPACHO } from '../route.provider';

interface Cifra {
  icono: string;
  cifra: string;
  etiqueta: string;
  tono: 'bien' | 'atencion' | 'urgente';
  ruta: string;
  params?: Record<string, string>;
}

interface Atajo {
  icono: string;
  titulo: string;
  texto: string;
  ruta: string;
  params?: Record<string, string>;
}

/**
 * La portada, siempre (ya no salta al chat ni a la hoja concentrado): saludo, las cifras del mes
 * (las mismas del chat)
 * y atajos a cada pantalla según el rol. Sin guardia a propósito: sin sesión el layout pinta su
 * propia portada y esta ruta no se monta.
 */
@Component({
  selector: 'app-inicio',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './inicio.component.html',
  styleUrls: ['./inicio.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InicioComponent implements OnInit {
  private readonly config = inject(ConfigStateService);
  private readonly permisos = inject(PermissionService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly boveda = inject(DocumentosService);
  private readonly cartera = inject(CarteraService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly chat = chatEncendido();

  readonly esEquipo = this.permisos.getGrantedPolicy('AuxiliarContable.Organizaciones');
  /** El despacho (Owner); el auxiliar es del equipo pero no ve la cartera. */
  readonly esDespacho = this.permisos.getGrantedPolicy(POLITICA_DEL_DESPACHO);
  readonly saludo: string;
  readonly cifras = signal<Cifra[]>([]);
  readonly cliente = signal<ClienteVisibleDto | null>(null);
  readonly atajos = computed<Atajo[]>(() => {
    const c = this.cliente();
    const deCliente = c ? { cliente: c.id } : undefined;
    const leyes: Atajo = { icono: 'bi-journal-text', titulo: 'Consultar leyes', texto: 'LISR, IVA, CFF, Miscelánea y NIF, con su cita.', ruta: '/leyes' };
    const asistente: Atajo[] = this.chat()
      ? [{ icono: 'bi-stars', titulo: 'Asistente', texto: 'Pregúntale lo que sea de tu contabilidad e impuestos.', ruta: '/asistente', params: deCliente }]
      : [];
    if (this.esEquipo) {
      // En el orden del menú del despacho y del auxiliar (2-dic-2026); la cartera, solo el despacho.
      const cartera: Atajo[] = this.esDespacho
        ? [{ icono: 'bi-grid-3x3-gap', titulo: 'Cartera', texto: 'Todos los clientes del mes con su semáforo.', ruta: '/cartera' }]
        : [];
      return [
        ...cartera,
        ...asistente,
        { icono: 'bi-stars', titulo: 'Mesa de trabajo', texto: 'El mes de cada cliente: pólizas, impuestos, DIOT y su respaldo.', ruta: '/mesa' },
        { icono: 'bi-calendar2-check', titulo: 'Conciliación mensual', texto: 'Carga el mes completo del cliente y concilia.', ruta: '/conciliacion-mensual' },
        { icono: 'bi-arrow-left-right', titulo: 'Cierre del mes', texto: 'Conciliar, aclarar lo que no tiene factura y cerrar.', ruta: '/conciliacion' },
        { icono: 'bi-shop', titulo: 'Mi negocio', texto: 'Lo que cada cliente contó de su negocio, proveedores y clientes.', ruta: '/mi-negocio' },
        { icono: 'bi-folder2-open', titulo: 'Mi información', texto: 'Facturas, dinero y control interno de cada cliente, amarrados por operación.', ruta: '/mi-informacion' },
        { icono: 'bi-cash-coin', titulo: 'Impuestos por pagar', texto: 'Cada impuesto del mes con su cálculo, hasta la factura.', ruta: '/impuestos' },
        { icono: 'bi-diagram-3', titulo: 'Estados financieros', texto: 'Situación financiera y resultados de cada cliente, con sus notas.', ruta: '/estados-financieros' },
        { icono: 'bi-person-badge', titulo: 'Nómina', texto: 'Trabajadores, periodos, IDSE y SUA de cada cliente.', ruta: '/nomina' },
        { icono: 'bi-folder2-open', titulo: 'Carpeta del mes', texto: 'La carpeta registrador del cliente para imprimir.', ruta: '/carpeta' },
        { icono: 'bi-clipboard-data', titulo: 'Vistazo rápido', texto: 'Lo que tiene y lo que debe cada cliente, resumido.', ruta: '/concentrado' },
        { icono: 'bi-person-lines-fill', titulo: 'Perfil fiscal', texto: 'RFC, régimen y datos de cada cliente.', ruta: '/perfil-fiscal' },
        { icono: 'bi-shield-lock', titulo: 'Contraseñas', texto: 'e.firma, sellos y CIEC de cada cliente, con tu NIP.', ruta: '/credenciales' },
        { icono: 'bi-journal-arrow-up', titulo: 'Subir ley municipal', texto: 'Las leyes estatales y municipales de cada cliente.', ruta: '/mis-leyes' },
        { icono: 'bi-journal-arrow-up', titulo: 'Leyes por actualizar', texto: 'Las leyes que subieron los clientes y ya pueden estar viejas.', ruta: '/leyes-por-actualizar' },
        leyes,
        { icono: 'bi-bank', titulo: 'Sentencias', texto: 'Cómo resuelven el TFJA y la SCJN, y qué hacer.', ruta: '/sentencias' },
        { icono: 'bi-map', titulo: 'Cobertura municipal', texto: 'Qué municipios cubre la biblioteca y qué clientes quedan fuera.', ruta: '/cobertura-municipal' },
        { icono: 'bi-question-circle', titulo: 'Ayuda', texto: 'Cómo se usa cada pantalla.', ruta: '/ayuda' },
      ];
    }
    // En el orden del menú del cliente
    return [
      { icono: 'bi-shop', titulo: 'Mi negocio', texto: 'Cuéntanos de tu negocio, tus proveedores y clientes.', ruta: '/mi-negocio', params: deCliente },
      ...asistente,
      { icono: 'bi-folder2-open', titulo: 'Mi información', texto: 'Sube tus facturas, estados de cuenta y tickets, y amárralos por operación.', ruta: '/mi-informacion', params: deCliente },
      { icono: 'bi-cash-coin', titulo: 'Impuestos por pagar', texto: 'Cada impuesto del mes con su cálculo, hasta la factura.', ruta: '/impuestos', params: deCliente },
      { icono: 'bi-diagram-3', titulo: 'Estados financieros', texto: 'Tu situación financiera y resultados, con sus notas.', ruta: '/estados-financieros', params: deCliente },
      { icono: 'bi-person-badge', titulo: 'Nómina', texto: 'Tus trabajadores, cada periodo y sus recibos.', ruta: '/nomina', params: deCliente },
      { icono: 'bi-folder2-open', titulo: 'Carpeta del mes', texto: 'Tu carpeta registrador para imprimir.', ruta: '/carpeta', params: deCliente },
      { icono: 'bi-clipboard-data', titulo: 'Vistazo rápido', texto: 'Lo que tienes y lo que debes, resumido.', ruta: '/concentrado', params: deCliente },
      { icono: 'bi-person-lines-fill', titulo: 'Perfil fiscal', texto: 'Sube tu constancia y revisa tus datos.', ruta: '/perfil-fiscal', params: deCliente },
      { icono: 'bi-shield-lock', titulo: 'Contraseñas', texto: 'Tu e.firma, sellos y CIEC, con su caducidad.', ruta: '/credenciales', params: deCliente },
      leyes,
      { icono: 'bi-question-circle', titulo: 'Ayuda', texto: 'Cómo se usa cada pantalla.', ruta: '/ayuda' },
    ];
  });

  constructor() {
    const usuario = this.config.getOne('currentUser') as { name?: string; userName?: string } | undefined;
    const hora = new Date().getHours();
    const parte = hora < 12 ? 'Buenos días' : hora < 19 ? 'Buenas tardes' : 'Buenas noches';
    const nombre = (usuario?.name || '').trim().split(' ')[0];
    this.saludo = nombre ? `${parte}, ${nombre}` : parte;
  }

  ngOnInit(): void {
    // «Inicio» es siempre su portada (pedido del 2-dic-2026): antes llevaba al asistente o a la hoja concentrado.
    if (this.esEquipo) {
      this.cifrasDelDespacho();
    } else {
      this.perfiles.clientes().subscribe({
        next: lista => {
          const elegido = lista.find(c => c.id === this.ruta.snapshot.queryParamMap.get('cliente')) ?? lista[0] ?? null;
          this.cliente.set(elegido);
          if (elegido) {
            this.cifrasDelCliente(elegido.id);
          }
        },
        error: () => undefined,
      });
    }
  }

  private cifrasDelDespacho(): void {
    const ahora = new Date();
    this.cartera.clientes(ahora.getFullYear(), ahora.getMonth() + 1).subscribe({
      next: lista => {
        // Las cifras llevan a la cartera (despacho) o a la mesa de trabajo (auxiliar).
        const ruta = this.esDespacho ? '/cartera' : '/mesa';
        const cuantos = (s: SemaforoDeCliente) => lista.filter(c => c.semaforo === s).length;
        const urgentes = cuantos(SemaforoDeCliente.Urgente);
        const atencion = cuantos(SemaforoDeCliente.Atencion);
        this.cifras.set([
          { icono: 'bi-exclamation-octagon', cifra: `${urgentes}`, etiqueta: urgentes === 1 ? 'cliente urgente' : 'clientes urgentes', tono: urgentes ? 'urgente' : 'bien', ruta },
          { icono: 'bi-hourglass-split', cifra: `${atencion}`, etiqueta: 'requieren atención', tono: atencion ? 'atencion' : 'bien', ruta },
          { icono: 'bi-check2-circle', cifra: `${cuantos(SemaforoDeCliente.AlDia)}`, etiqueta: `al día en ${MESES[ahora.getMonth()]}`, tono: 'bien', ruta },
        ]);
      },
      error: () => undefined,
    });
  }

  /** Las mismas cifras que enseñaba el chat: perfil, documentos del mes y constancia. */
  private cifrasDelCliente(id: string): void {
    const ahora = new Date();
    let perfil: Cifra | null = null;
    let documentos: Cifra | null = null;
    let constancia: Cifra | null = null;
    const publicar = () => this.cifras.set([perfil, documentos, constancia].filter((c): c is Cifra => !!c));
    const params = { cliente: id };

    this.perfiles.obtener(id).subscribe({
      next: p => {
        const llenos = p.campos.filter(c => c.valor?.trim()).length;
        const porcentaje = p.campos.length ? Math.round((llenos * 100) / p.campos.length) : 0;
        perfil = { icono: 'bi-person-lines-fill', cifra: `${porcentaje}%`, etiqueta: 'perfil fiscal', ruta: '/perfil-fiscal', params,
          tono: porcentaje >= 100 ? 'bien' : porcentaje >= 50 ? 'atencion' : 'urgente' };
        constancia = p.csf
          ? { icono: 'bi-file-earmark-check', cifra: 'Lista', etiqueta: 'constancia fiscal', tono: 'bien', ruta: '/perfil-fiscal', params }
          : { icono: 'bi-file-earmark-arrow-up', cifra: 'Falta', etiqueta: 'constancia fiscal · súbela', tono: 'urgente', ruta: '/perfil-fiscal', params };
        publicar();
      },
      error: () => undefined,
    });
    this.boveda.resumen(id).subscribe({
      next: r => {
        const delMes = r.filter(x => x.anio === ahora.getFullYear() && x.mes === ahora.getMonth() + 1).reduce((s, x) => s + x.cantidad, 0);
        documentos = { icono: 'bi-folder2-open', cifra: `${delMes}`, etiqueta: `documentos de ${MESES[ahora.getMonth()]}`,
          tono: delMes ? 'bien' : 'atencion', ruta: '/mi-informacion', params };
        publicar();
      },
      error: () => undefined,
    });
  }
}
