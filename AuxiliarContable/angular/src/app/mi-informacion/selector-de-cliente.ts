import { InjectionToken } from '@angular/core';

/**
 * «Mi información» pone el selector de cliente hasta arriba (encima de Modo usuario / Modo contador) para todas sus
 * pestañas. Las pantallas que traen su propio selector lo esconden cuando viven ahí.
 */
export const SELECTOR_DE_CLIENTE_ARRIBA = new InjectionToken<boolean>('SELECTOR_DE_CLIENTE_ARRIBA');
