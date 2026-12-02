import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DocumentosService, MESES } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { MAX_POR_TIPO, Periodo, ZONAS_DEL_PERIODO, ZonaDelPeriodo, destinoDe, mesDelPeriodo, textoDelPeriodo } from './periodo';

interface Avance {
  total: number;
  hechos: number;
  duplicados: number;
  errores: { nombre: string; motivo: string }[];
}

/**
 * «Mi información › Subir varios días»: la semana, la quincena o el mes de una vez, en tres casillas (facturas,
 * banco y control interno): la casilla dice qué es cada archivo, así no hay que buscarlo después. Hasta 100 por
 * casilla en cada subida. Es menos efectivo que el día a día: se usa solo si hace falta. También lo usa el despacho.
 */
@Component({
  selector: 'app-subir-periodo',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './subir-periodo.component.html',
  styleUrls: ['./subir-periodo.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SubirPeriodoComponent implements OnInit {
  private readonly boveda = inject(DocumentosService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly zonas = ZONAS_DEL_PERIODO;
  readonly maximo = MAX_POR_TIPO;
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
    const archivos = Array.from(entrada.files ?? []);
    entrada.value = '';
    const id = this.clienteId();
    this.error.set(null);
    if (!id || !archivos.length) {
      return;
    }
    if (archivos.length > MAX_POR_TIPO) {
      this.error.set(`Son ${archivos.length} archivos: por ahora caben hasta ${MAX_POR_TIPO} por casilla en cada subida. Súbelos en tandas.`);
      return;
    }
    const { anio, mes } = mesDelPeriodo(this.fecha());
    const avance: Avance = { total: archivos.length, hechos: 0, duplicados: 0, errores: [] };
    const poner = () => this.avances.update(a => ({ ...a, [zona]: { ...avance, errores: [...avance.errores] } }));
    poner();
    let siguiente = 0;
    const trabajador = async () => {
      while (siguiente < archivos.length) {
        const a = archivos[siguiente++];
        try {
          if (zona === 'facturas' && /\.zip$/i.test(a.name)) {
            const r = await firstValueFrom(this.boveda.subirZip(id, a));
            avance.duplicados += r.repetidas;
          } else {
            const [tipo, conMes] = destinoDe(zona, a);
            const r = await firstValueFrom(conMes ? this.boveda.subir(id, tipo, a, anio, mes) : this.boveda.subir(id, tipo, a));
            if (r.esDuplicado) {
              avance.duplicados++;
            }
          }
        } catch (e) {
          avance.errores.push({ nombre: a.name, motivo: mensajeDeError(e, 'No se pudo subir.') });
        }
        avance.hechos++;
        poner();
      }
    };
    await Promise.all([trabajador(), trabajador(), trabajador(), trabajador()]);
  }

  nombreDelMes(m: number): string {
    return (MESES[m - 1] ?? '').toLowerCase();
  }

  readonly Tipo = TipoDeDocumento;
}
