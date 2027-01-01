import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MESES } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { DescargasDelCliente, DescargasService, PedidoDeDescarga, diasDelMes, estadoDeLaAutomatica } from './descargas.service';
import { SELECTOR_DE_CLIENTE_ARRIBA } from './selector-de-cliente';

/** 'portal' = Descargador SAT (el despacho entra al portal con la CIEC); 'automatica' = con la e.firma, sola. */
export type ModoDeDescarga = 'portal' | 'automatica';

/**
 * «Mi información › Facturas › Descargador SAT / Descarga automática». El cliente elige el año, el mes (o unos días) y
 * si son emitidas o recibidas. En el Descargador SAT da su RFC y su contraseña del SAT y el despacho las baja; en la
 * automática no se le pide nada: se usa la e.firma que ya está en Contraseñas. Abajo, lo que ya está en el sistema por
 * mes y cómo van las descargas; lo repetido (mismo folio fiscal) no entra dos veces.
 */
@Component({
  selector: 'app-descargas-sat',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe],
  templateUrl: './descargas-sat.component.html',
  styleUrls: ['./descargas-sat.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DescargasSatComponent implements OnInit {
  /** Dentro de «Mi información» el selector de cliente está arriba, no aquí. */
  readonly selectorArriba = inject(SELECTOR_DE_CLIENTE_ARRIBA, { optional: true }) ?? false;
  private readonly servicio = inject(DescargasService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly modo: ModoDeDescarga = this.ruta.snapshot.data['modo'] === 'automatica' ? 'automatica' : 'portal';
  readonly meses = MESES;
  readonly estadoDeLaAutomatica = estadoDeLaAutomatica;
  readonly hoy = new Date();
  readonly anios = Array.from({ length: 6 }, (_, i) => this.hoy.getFullYear() - i);

  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly datos = signal<DescargasDelCliente | null>(null);
  readonly error = signal<string | null>(null);
  readonly trabajando = signal(false);

  readonly anio = signal(this.hoy.getFullYear());
  readonly mes = signal(this.hoy.getMonth() + 1);
  readonly porDias = signal(false);
  readonly diaDesde = signal(1);
  readonly diaHasta = signal(this.hoy.getDate());
  readonly emitidas = signal(true);
  readonly recibidas = signal(true);
  readonly rfc = signal('');
  readonly contrasena = signal('');
  readonly cambiarContrasena = signal(false);
  readonly consentimiento = signal(false);
  readonly nota = signal('');

  readonly dias = computed(() => diasDelMes(this.anio(), this.mes()));
  /** En el Descargador SAT se piden los datos si no hay CIEC guardada o si quiere cambiarla. */
  readonly pideDatos = computed(() => this.modo === 'portal' && (!this.datos()?.tieneCiec || this.cambiarContrasena()));
  readonly totales = computed(() => (this.datos()?.meses ?? []).reduce(
    (t, m) => ({ emitidas: t.emitidas + m.emitidas, recibidas: t.recibidas + m.recibidas, sinLeer: t.sinLeer + m.sinLeer }),
    { emitidas: 0, recibidas: 0, sinLeer: 0 }));

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap.get('cliente');
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const elegido = lista.find(c => c.id === q) ?? (lista.length === 1 ? lista[0] : null);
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

  ponerAnio(a: number): void {
    this.anio.set(+a);
    this.ajustarDias();
    this.cargar();
  }

  ponerMes(m: number): void {
    this.mes.set(+m);
    this.ajustarDias();
  }

  private ajustarDias(): void {
    const ultimo = this.dias().length;
    this.diaDesde.update(d => Math.min(d, ultimo));
    this.diaHasta.update(d => Math.min(d, ultimo));
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.servicio.get(id, this.anio()).subscribe({
      next: d => {
        this.datos.set(d);
        if (!this.rfc() && d.rfcDeLaCiec) {
          this.rfc.set(d.rfcDeLaCiec);
        }
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo ver qué facturas hay.')),
    });
  }

  pedido(): PedidoDeDescarga {
    const p: PedidoDeDescarga = {
      anio: this.anio(), mes: this.mes(), emitidas: this.emitidas(), recibidas: this.recibidas(),
      diaDesde: this.porDias() ? this.diaDesde() : null, diaHasta: this.porDias() ? this.diaHasta() : null,
    };
    if (this.modo === 'portal') {
      p.nota = this.nota().trim() || null;
      if (this.pideDatos()) {
        p.rfc = this.rfc().trim().toUpperCase();
        p.contrasena = this.contrasena();
        p.consentimiento = this.consentimiento();
      }
    }
    return p;
  }

  /** Lo que falta para poder mandar (null si ya se puede). */
  readonly falta = computed(() => {
    if (!this.emitidas() && !this.recibidas()) {
      return 'Elige emitidas, recibidas o las dos.';
    }
    if (this.porDias() && this.diaDesde() > this.diaHasta()) {
      return 'El primer día no puede ser después del último.';
    }
    if (this.pideDatos()) {
      if (this.rfc().trim().length < 12) {
        return 'Escribe tu RFC.';
      }
      if (!this.contrasena()) {
        return 'Escribe tu contraseña del SAT.';
      }
      if (!this.consentimiento()) {
        return 'Marca la autorización para que el despacho la use.';
      }
    }
    return null;
  });

  mandar(): void {
    const id = this.clienteId();
    if (!id || this.falta() || this.trabajando()) {
      return;
    }
    this.trabajando.set(true);
    this.error.set(null);
    const llamada = this.modo === 'portal' ? this.servicio.pedirAlDespacho(id, this.pedido()) : this.servicio.descargarAhora(id, this.pedido());
    llamada.subscribe({
      next: d => {
        this.trabajando.set(false);
        this.datos.set(d);
        this.contrasena.set('');
        this.cambiarContrasena.set(false);
        this.nota.set('');
      },
      error: e => {
        this.trabajando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo pedir la descarga.'));
      },
    });
  }

  revisar(): void {
    const id = this.clienteId();
    if (!id || this.trabajando()) {
      return;
    }
    this.trabajando.set(true);
    this.servicio.revisar(id, this.anio()).subscribe({
      next: d => {
        this.trabajando.set(false);
        this.datos.set(d);
      },
      error: e => {
        this.trabajando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo revisar con el SAT.'));
      },
    });
  }

  nombreDelMes(m: number): string {
    return this.meses[m - 1] ?? '';
  }
}
