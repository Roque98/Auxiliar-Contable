import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { mesPorOmision } from '../concentrado/concentrado';
import { MESES } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { CarpetaDelMesDto, CarpetaService } from './carpeta.service';

/**
 * «Carpeta»: el registrador del mes como lo guarda el contador (estados de cuenta, ingresos y egresos del día 1 al
 * último, cada uno con su factura, ticket y transacción). En pantalla es una carpeta de palanca que se abre; el PDF es
 * tamaño carta para imprimirlo y tenerlo en físico sin ir a dejarlo.
 */
@Component({
  selector: 'app-carpeta',
  standalone: true,
  imports: [CurrencyPipe, FormsModule],
  templateUrl: './carpeta.component.html',
  styleUrls: ['./carpeta.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CarpetaComponent implements OnInit {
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

  private cargar(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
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
    this.bajando.set(true);
    this.error.set(null);
    this.api.pdf(id, c.anio, c.mes).subscribe({
      next: blob => {
        this.bajando.set(false);
        const url = URL.createObjectURL(blob);
        const enlace = document.createElement('a');
        enlace.href = url;
        enlace.download = `Carpeta ${c.cliente} ${c.anio}-${String(c.mes).padStart(2, '0')}.pdf`;
        enlace.click();
        setTimeout(() => URL.revokeObjectURL(url), 10_000);
      },
      error: e => {
        this.bajando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo armar la carpeta.'));
      },
    });
  }
}
