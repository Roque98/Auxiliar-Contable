import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Circulo } from './circulos';

/** Un círculo de la bitácora: se llena según su avance, con el color de su tono. */
@Component({
  selector: 'app-circulo',
  standalone: true,
  template: `<span class="ci" [attr.data-tono]="c().tono" [style.--ci-avance.%]="c().avance" [style.--ci-tam]="tam()"
    role="img" [attr.aria-label]="c().explicacion" [attr.title]="c().explicacion"></span>`,
  styles: [`
    :host { display: inline-flex; }
    .ci {
      --ci-color: var(--ig-gris-medio);
      width: var(--ci-tam, 1rem); height: var(--ci-tam, 1rem); border-radius: 50%; display: inline-block; flex: none;
      background: conic-gradient(var(--ci-color) var(--ci-avance, 0%), transparent 0);
      box-shadow: inset 0 0 0 2px var(--ci-color);
    }
    .ci[data-tono='completo'] { --ci-color: var(--ig-exito); }
    .ci[data-tono='efectivo'] { --ci-color: #7c5cbf; }
    .ci[data-tono='no_aplica'] { --ci-color: #7f93ad; }
    .ci[data-tono='no_hay'] { --ci-color: var(--ig-alerta); }
    .ci[data-tono='revisar'] { --ci-color: var(--ig-error); }
    .ci[data-tono='pendiente'] { --ci-color: var(--ig-texto-secundario); }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CirculoComponent {
  readonly c = input.required<Circulo>();
  readonly tam = input('1rem');
}
