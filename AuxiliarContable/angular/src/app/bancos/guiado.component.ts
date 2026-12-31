import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DocumentosService, TipoDeDocumento } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { OperacionesService } from '../mi-informacion/operaciones.service';
import { CLASES, ClaseDeBanco, DatosDeLaCuenta, RevisionBancoService, SIGNOS, TIPOS_DE_CUENTA, TipoDeCuenta, tituloDeClase } from './revision-banco.service';

type Paso = 'clase' | 'cuenta' | 'banco' | 'saldos' | 'signo' | 'subir';

/**
 * El manual guiado de bancos (Excel «Para claudio»): primero qué vas a subir, luego qué cuenta es (crédito, débito,
 * SOFIPO), banco y terminación, saldos (y en crédito intereses y pago para no generar intereses), cómo marca el banco
 * las entradas y salidas, y hasta el final se sube el archivo. Con eso se lee mejor y se pasa a «esta es la información
 * que leí».
 */
@Component({
  selector: 'app-guiado-de-bancos',
  imports: [FormsModule, RouterLink],
  templateUrl: './guiado.component.html',
  styleUrl: './revision-banco.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GuiadoDeBancosComponent implements OnInit {
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly documentos = inject(DocumentosService);
  private readonly revision = inject(RevisionBancoService);
  private readonly operaciones = inject(OperacionesService);

  readonly clases = CLASES;
  readonly tiposDeCuenta = TIPOS_DE_CUENTA;
  readonly signos = SIGNOS;
  readonly titulo = tituloDeClase;

  readonly clienteId = signal<string | null>(null);
  readonly paso = signal<Paso>('clase');
  readonly historial = signal<Paso[]>([]);
  readonly ocupado = signal(false);
  readonly error = signal<string | null>(null);
  readonly datos = signal<DatosDeLaCuenta>({ clase: 'estado_de_cuenta' });

  readonly esCredito = computed(() => this.datos().tipoDeCuenta === 'credito');
  readonly numeroDePaso = computed(() => ['clase', 'cuenta', 'banco', 'saldos', 'signo', 'subir'].indexOf(this.paso()) + 1);

  ngOnInit(): void {
    this.clienteId.set(this.ruta.snapshot.queryParamMap.get('cliente'));
  }

  private ir(p: Paso): void {
    this.historial.update(h => [...h, this.paso()]);
    this.paso.set(p);
  }

  regresar(): void {
    const h = this.historial();
    if (h.length) {
      this.paso.set(h[h.length - 1]);
      this.historial.set(h.slice(0, -1));
    }
  }

  elegirClase(clase: ClaseDeBanco): void {
    this.datos.update(d => ({ ...d, clase }));
    // Una transferencia suelta no necesita más preguntas: se guarda y se amarra sola.
    this.ir(clase === 'transferencia' ? 'subir' : 'cuenta');
  }

  elegirCuenta(tipo: TipoDeCuenta): void {
    this.datos.update(d => ({ ...d, tipoDeCuenta: tipo }));
    this.ir('banco');
  }

  siguiente(p: Paso): void {
    this.ir(p);
  }

  cambiar<K extends keyof DatosDeLaCuenta>(campo: K, valor: DatosDeLaCuenta[K]): void {
    this.datos.update(d => ({ ...d, [campo]: valor === '' ? null : valor }));
  }

  elegirSigno(signo: DatosDeLaCuenta['signo']): void {
    this.datos.update(d => ({ ...d, signo }));
    this.ir('subir');
  }

  async subir(evento: Event): Promise<void> {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    entrada.value = '';
    const org = this.clienteId();
    if (!archivo || !org) return;
    this.ocupado.set(true);
    this.error.set(null);
    const hoy = new Date();
    const datos = this.datos();
    const esTransferencia = datos.clase === 'transferencia';
    try {
      // El estado de cuenta se acomoda en el mes que lea el motor (mes 0); la transferencia, en el de hoy.
      const r = await firstValueFrom(this.documentos.subir(org,
        esTransferencia ? TipoDeDocumento.ComprobanteDePago : TipoDeDocumento.EstadoDeCuenta, archivo,
        hoy.getFullYear(), esTransferencia ? hoy.getMonth() + 1 : 0));
      const id = r.documento.id;
      await firstValueFrom(this.revision.guardar(org, id, { ...datos, terminacion: datos.terminacion?.trim() || null, movimientos: null, confirmar: false }));
      if (esTransferencia) {
        // Abre (o encuentra) su operación para amarrarla con su factura y su control interno.
        this.operaciones.deDocumento(org, id).subscribe({ error: () => undefined });
      }
      await this.router.navigate(['/mi-informacion/dinero/revisar', id], { queryParams: { cliente: org } });
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se pudo subir.'));
    } finally {
      this.ocupado.set(false);
    }
  }
}
