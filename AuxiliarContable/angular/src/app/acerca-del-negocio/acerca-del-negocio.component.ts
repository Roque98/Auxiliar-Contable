import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { AcercaDelNegocioDto, AcercaDelNegocioService } from './acerca-del-negocio.service';

/** Ideas para empezar a escribir: lo que un buen consultor preguntaría antes de aconsejar. */
export const PREGUNTAS_GUIA = [
  '¿A qué te dedicas y desde cuándo?',
  '¿Qué vendes o qué servicio das? ¿Cuál es lo que más te deja?',
  '¿A quién le vendes: público en general, empresas, gobierno, al extranjero?',
  '¿Cómo te pagan: efectivo, transferencia, tarjeta, plataformas como Mercado Libre o Uber?',
  '¿Tienes local, bodega, vehículos o trabajadores?',
  '¿Qué planes tienes este año o qué te preocupa (crecer, contratar, comprar algo grande, ordenar tus números)?',
];

/**
 * «Mi negocio › Platícame de tu negocio»: lo que el cliente escribe aquí, en sus palabras, lo lee el asistente en cada
 * plática para que sus consejos le queden a su negocio (como cuando a alguien le preguntas a qué se dedica). Va dentro
 * de «Mi negocio», que ya eligió el cliente.
 */
@Component({
  selector: 'app-acerca-del-negocio',
  standalone: true,
  imports: [DatePipe, FormsModule],
  templateUrl: './acerca-del-negocio.component.html',
  styleUrls: ['./acerca-del-negocio.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AcercaDelNegocioComponent {
  private readonly api = inject(AcercaDelNegocioService);

  readonly organizacionId = input.required<string>();
  readonly preguntas = PREGUNTAS_GUIA;
  readonly datos = signal<AcercaDelNegocioDto | null>(null);
  readonly texto = signal('');
  readonly guardando = signal(false);
  readonly guardado = signal(false);
  readonly error = signal<string | null>(null);

  /** Hay algo escrito que todavía no se guarda. */
  readonly cambiado = computed(() => (this.datos()?.texto ?? '') !== this.texto().trim());

  constructor() {
    effect(() => this.cargar(this.organizacionId()));
  }

  private cargar(id: string): void {
    this.datos.set(null);
    this.guardado.set(false);
    this.error.set(null);
    this.api.get(id).subscribe({
      next: d => {
        this.datos.set(d);
        this.texto.set(d.texto);
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar lo que contaste de tu negocio.')),
    });
  }

  escribir(valor: string): void {
    this.texto.set(valor);
    this.guardado.set(false);
  }

  guardar(): void {
    if (this.guardando()) {
      return;
    }
    this.guardando.set(true);
    this.error.set(null);
    this.api.guardar(this.organizacionId(), this.texto()).subscribe({
      next: d => {
        this.datos.set(d);
        this.texto.set(d.texto);
        this.guardando.set(false);
        this.guardado.set(true);
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar. Intenta de nuevo.'));
      },
    });
  }
}
