import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnChanges, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CredencialesDto, CredencialesService } from '../credenciales/credenciales.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { DatoDelPerfilDto, GrupoDeCampos, PerfilFiscalDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';

/** Campos de la constancia que se muestran en el resumen, en este orden. */
const DE_LA_CONSTANCIA = ['rfc', 'nombre', 'curp', 'tipo_persona', 'regimenes', 'obligaciones', 'actividades_economicas',
  'domicilio_fiscal', 'codigo_postal', 'estatus_padron', 'fecha_inicio_operaciones', 'fecha_emision_csf'];

/**
 * «Mi negocio › Datos del contribuyente» (Excel «Para claudio»): lo de la constancia (RFC, régimen, obligaciones, a qué
 * se dedica, domicilio) y el estado de la e.firma, la CIEC y los sellos, en una sola vista. Se capturan y actualizan en
 * Perfil fiscal y en Credenciales; aquí solo se resumen, sin contraseñas.
 */
@Component({
  selector: 'app-contribuyente',
  standalone: true,
  imports: [DatePipe, RouterLink],
  templateUrl: './contribuyente.component.html',
  styleUrls: ['./contribuyente.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContribuyenteComponent implements OnChanges {
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly credenciales = inject(CredencialesService);

  readonly organizacionId = input.required<string>();

  readonly perfil = signal<PerfilFiscalDto | null>(null);
  readonly llaves = signal<CredencialesDto | null>(null);
  readonly sinAccesoALlaves = signal(false);
  readonly error = signal<string | null>(null);

  readonly datos = computed(() => {
    const campos = this.perfil()?.campos ?? [];
    return DE_LA_CONSTANCIA.map(c => campos.find(x => x.clave === c)).filter((c): c is DatoDelPerfilDto => !!c);
  });
  readonly operacion = computed(() => (this.perfil()?.campos ?? []).filter(c => c.grupo === GrupoDeCampos.Operacion && !!c.valor));
  readonly porConfirmar = computed(() => (this.perfil()?.campos ?? []).filter(c => !!c.valor && !c.confirmado).length);

  ngOnChanges(): void {
    const id = this.organizacionId();
    this.perfiles.obtener(id).subscribe({
      next: p => this.perfil.set(p),
      error: e => this.error.set(mensajeDeError(e, 'No se pudieron cargar los datos del contribuyente.')),
    });
    // Las credenciales pueden estar restringidas para quien mira: entonces solo se ofrece el enlace
    this.credenciales.obtener(id).subscribe({
      next: c => this.llaves.set(c),
      error: () => this.sinAccesoALlaves.set(true),
    });
  }

  /** Las listas de la constancia vienen separadas por renglón o punto y coma. */
  lista(valor: string | null | undefined): string[] {
    return (valor ?? '').split(/\r?\n|;/).map(x => x.trim()).filter(x => !!x);
  }

  esLista(clave: string): boolean {
    return clave === 'regimenes' || clave === 'obligaciones' || clave === 'actividades_economicas';
  }

  estado(dias: number | null | undefined, porVencer: boolean | undefined): 'vencida' | 'por_vencer' | 'vigente' {
    return (dias ?? 0) < 0 ? 'vencida' : porVencer ? 'por_vencer' : 'vigente';
  }
}
