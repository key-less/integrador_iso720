import { describe, expect, it, vi } from 'vitest';
import { IntentoVenta, generarClaveOperacion } from './intentoVenta';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('IntentoVenta (claveOperacion)', () => {
  it('genera un UUID v4', () => {
    expect(generarClaveOperacion()).toMatch(UUID);
    expect(generarClaveOperacion()).not.toBe(generarClaveOperacion());
  });

  it('genera la clave una sola vez por intento', () => {
    const generar = vi.fn(() => 'clave-1');
    const intento = new IntentoVenta(generar);
    expect(intento.claveActual).toBeNull();
    expect(intento.claveParaEnvio()).toBe('clave-1');
    expect(intento.claveParaEnvio()).toBe('clave-1');
    expect(generar).toHaveBeenCalledOnce();
  });

  it('tras un error de red reutiliza la MISMA clave en el reintento y marca el resultado como incierto', () => {
    const generar = vi.fn().mockReturnValueOnce('clave-1').mockReturnValueOnce('clave-2');
    const intento = new IntentoVenta(generar);

    const primera = intento.claveParaEnvio();
    intento.registrar('incierto');
    expect(intento.incierto).toBe(true);

    expect(intento.claveParaEnvio()).toBe(primera);
    expect(generar).toHaveBeenCalledOnce();
  });

  it('tras un rechazo 4xx (nada se registró) el envío corregido es un intento nuevo, con otra clave', () => {
    const intento = new IntentoVenta(vi.fn().mockReturnValueOnce('clave-1').mockReturnValueOnce('clave-2'));
    intento.claveParaEnvio();
    intento.registrar('incierto');
    intento.registrar('rechazo');
    expect(intento.incierto).toBe(false);
    expect(intento.claveParaEnvio()).toBe('clave-2');
  });

  it('después de un éxito, la siguiente venta usa una clave nueva', () => {
    const intento = new IntentoVenta(vi.fn().mockReturnValueOnce('clave-1').mockReturnValueOnce('clave-2'));
    intento.claveParaEnvio();
    intento.registrar('exito');
    expect(intento.claveActual).toBeNull();
    expect(intento.claveParaEnvio()).toBe('clave-2');
  });

  it('descartar un intento incierto libera la clave', () => {
    const intento = new IntentoVenta(vi.fn().mockReturnValueOnce('clave-1').mockReturnValueOnce('clave-2'));
    intento.claveParaEnvio();
    intento.registrar('incierto');
    intento.descartar();
    expect(intento.incierto).toBe(false);
    expect(intento.claveParaEnvio()).toBe('clave-2');
  });
});
