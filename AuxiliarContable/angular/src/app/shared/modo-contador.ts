import { PermissionService } from '@abp/ng.core';
import { Injectable, computed, inject, signal } from '@angular/core';

const CLAVE = 'ig-modo-contador';

/**
 * La «linterna» de Mi información (Excel «Para claudio»): modo usuario (el cliente sube y contesta las preguntas) o modo
 * contador (el despacho sube por él, de golpe, y el sistema relaciona sin preguntar). Solo el equipo del despacho la ve;
 * se recuerda en este navegador.
 */
@Injectable({ providedIn: 'root' })
export class ModoContador {
  readonly esEquipo = inject(PermissionService).getGrantedPolicy('AuxiliarContable.Organizaciones');
  private readonly elegido = signal(leer());

  /** Encendido solo si es del equipo y lo eligió. */
  readonly activo = computed(() => this.esEquipo && this.elegido());

  poner(contador: boolean): void {
    this.elegido.set(contador);
    try {
      localStorage.setItem(CLAVE, contador ? '1' : '0');
    } catch {
      // Sin almacenamiento (modo privado): dura lo que dure la página.
    }
  }
}

function leer(): boolean {
  try {
    return localStorage.getItem(CLAVE) === '1';
  } catch {
    return false;
  }
}
