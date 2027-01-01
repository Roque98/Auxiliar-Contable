import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DocumentosService, MESES } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { MesaService } from '../mesa/mesa.service';
import { ModoContador } from '../shared/modo-contador';
import { OperacionesService } from './operaciones.service';
import { DeUnaVezComponent } from './de-una-vez.component';
import { MAX_POR_TIPO, Periodo, ZONAS_DEL_PERIODO, ZONA_AUTOMATICA, ZonaDelPeriodo, destinoDe, detectarZona, esBasura, mesDelPeriodo, textoDelPeriodo } from './periodo';
import { SELECTOR_DE_CLIENTE_ARRIBA } from './selector-de-cliente';

/** En modo contador caben más archivos por subida (un mes entero de un cliente). */
const MAX_DEL_CONTADOR = 500;

interface Avance {
  total: number;
  hechos: number;
  duplicados: number;
  errores: { nombre: string; motivo: string }[];
  /** Modo contador: a qué casilla se fue cada archivo revuelto. */
  repartidos?: Partial<Record<string, number>>;
  /** Modo contador: lo que se relacionó solo al terminar. */
  relacion?: string;
}

/**
 * «Mi información › Subir varios días»: la semana, la quincena o el mes de una vez, en tres casillas (facturas,
 * banco y control interno): la casilla dice qué es cada archivo, así no hay que buscarlo después. Hasta 100 por
 * casilla en cada subida. Es menos efectivo que el día a día: se usa solo si hace falta. También lo usa el despacho.
 */
@Component({
  selector: 'app-subir-periodo',
  standalone: true,
  imports: [FormsModule, RouterLink, DeUnaVezComponent],
  templateUrl: './subir-periodo.component.html',
  styleUrls: ['./subir-periodo.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SubirPeriodoComponent implements OnInit {
  /** Dentro de «Mi información» el selector de cliente está arriba, no aquí. */
  readonly selectorArriba = inject(SELECTOR_DE_CLIENTE_ARRIBA, { optional: true }) ?? false;
  private readonly boveda = inject(DocumentosService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private readonly operaciones = inject(OperacionesService);
  private readonly mesa = inject(MesaService);
  readonly modo = inject(ModoContador);
  readonly zonas = computed(() => (this.modo.activo() ? [ZONA_AUTOMATICA, ...ZONAS_DEL_PERIODO] : ZONAS_DEL_PERIODO));
  readonly maximo = computed(() => (this.modo.activo() ? MAX_DEL_CONTADOR : MAX_POR_TIPO));
  readonly titulos: Record<string, string> = { facturas: 'facturas', banco: 'banco', control: 'control interno', nomina: 'nómina' };
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly periodo = signal<Periodo>('semana');
  readonly fecha = signal(new Date().toISOString().slice(0, 10));
  readonly avances = signal<Partial<Record<ZonaDelPeriodo, Avance>>>({});
  readonly error = signal<string | null>(null);
  readonly texto = computed(() => textoDelPeriodo(this.periodo(), this.fecha()));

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
    this.avances.set({});
    void this.router.navigate([], { queryParams: { cliente: id }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  /** Sube lo de una casilla, cuatro a la vez; un error no detiene a los demás. */
  async subir(evento: Event, zona: ZonaDelPeriodo): Promise<void> {
    const entrada = evento.target as HTMLInputElement;
    const archivos = Array.from(entrada.files ?? []).filter(a => !esBasura(a.name));
    entrada.value = '';
    const id = this.clienteId();
    this.error.set(null);
    if (!id || !archivos.length) {
      return;
    }
    if (archivos.length > this.maximo()) {
      this.error.set(`Son ${archivos.length} archivos: por ahora caben hasta ${this.maximo()} por casilla en cada subida. Súbelos en tandas.`);
      return;
    }
    const contador = this.modo.activo();
    const subidos: { id: string; tipo: TipoDeDocumento; fecha: string }[] = [];
    const { anio, mes } = mesDelPeriodo(this.fecha());
    const avance: Avance = { total: archivos.length, hechos: 0, duplicados: 0, errores: [], repartidos: zona === 'auto' ? {} : undefined };
    const poner = () => this.avances.update(a => ({ ...a, [zona]: { ...avance, errores: [...avance.errores] } }));
    poner();
    let siguiente = 0;
    const trabajador = async () => {
      while (siguiente < archivos.length) {
        const a = archivos[siguiente++];
        try {
          const casilla = zona === 'auto' ? detectarZona(a) : zona;
          if (avance.repartidos) {
            avance.repartidos[casilla] = (avance.repartidos[casilla] ?? 0) + 1;
          }
          if (casilla === 'facturas' && /\.zip$/i.test(a.name)) {
            const r = await firstValueFrom(this.boveda.subirZip(id, a));
            avance.duplicados += r.repetidas;
          } else {
            const [tipo, conMes] = destinoDe(zona, a);
            const r = await firstValueFrom(conMes ? this.boveda.subir(id, tipo, a, anio, mes) : this.boveda.subir(id, tipo, a));
            if (r.esDuplicado) {
              avance.duplicados++;
            }
            subidos.push({ id: r.documento.id, tipo: r.documento.tipo, fecha: r.documento.fecha });
          }
        } catch (e) {
          avance.errores.push({ nombre: a.name, motivo: mensajeDeError(e, 'No se pudo subir.') });
        }
        avance.hechos++;
        poner();
      }
    };
    await Promise.all([trabajador(), trabajador(), trabajador(), trabajador()]);
    if (contador) {
      avance.relacion = 'Relacionando sin preguntar…';
      poner();
      avance.relacion = await this.relacionar(id, subidos, anio, mes);
      poner();
    }
  }

  /**
   * Modo contador: lo subido se relaciona solo, sin preguntas. Cada factura, transferencia, ticket o documento de nómina
   * abre (o encuentra) su operación y se amarra con lo que ya había; con estados de cuenta, se amarra el banco del mes.
   */
  private async relacionar(id: string, subidos: { id: string; tipo: TipoDeDocumento; fecha: string }[], anio: number, mes: number): Promise<string> {
    const conOperacion = subidos.filter(s => [TipoDeDocumento.Cfdi, TipoDeDocumento.ComprobanteDePago, TipoDeDocumento.ControlInterno].includes(s.tipo));
    let operaciones = 0;
    let siguiente = 0;
    const trabajador = async () => {
      while (siguiente < conOperacion.length) {
        const s = conOperacion[siguiente++];
        try {
          await firstValueFrom(this.operaciones.deDocumento(id, s.id));
          operaciones++;
        } catch {
          // Lo que no se pudo relacionar queda en «Todo» para hacerlo a mano.
        }
      }
    };
    await Promise.all([trabajador(), trabajador(), trabajador()]);
    const meses = new Set(subidos.filter(s => s.tipo === TipoDeDocumento.EstadoDeCuenta)
      .map(s => (s.fecha ? s.fecha.substring(0, 7) : `${anio}-${String(mes).padStart(2, '0')}`)));
    let amarradas = 0;
    for (const m of meses) {
      const [a, mm] = m.split('-').map(Number);
      try {
        const r = await firstValueFrom(this.mesa.amarrarBanco(id, a, mm));
        amarradas += r.porUuid + r.porRegla + r.porClaude;
      } catch {
        // Sin motor o sin estados que leer: se amarra después desde la mesa.
      }
    }
    const partes = [`${operaciones} operación(es) relacionada(s)`];
    if (meses.size) partes.push(`${amarradas} movimiento(s) del banco amarrado(s)`);
    return `Listo: ${partes.join(' · ')}. Revisa lo que quedó pendiente en la «Bitácora de conciliación».`;
  }

  nombreDelMes(m: number): string {
    return (MESES[m - 1] ?? '').toLowerCase();
  }

  readonly Tipo = TipoDeDocumento;
}
