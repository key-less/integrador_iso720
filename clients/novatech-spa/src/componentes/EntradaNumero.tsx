import { useEffect, useState, type InputHTMLAttributes } from 'react';

type PropsBase = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'type' | 'min' | 'max'>;

interface Props extends PropsBase {
  valor: number;
  min: number;
  max: number;
  /** Solo enteros (cantidades, días) o decimales (porcentajes). */
  entero?: boolean;
  alCambiar(valor: number): void;
}

/**
 * Campo numérico que deja escribir libremente. Un `<input type="number">` controlado que se acota en cada
 * tecla impide borrar y reescribir (borrar "1" lo vuelve a poner en 1 y escribir "45" termina en "145").
 * Aquí el texto se guarda tal cual; el valor solo se confirma cuando es válido, y al salir del campo
 * se muestra el último valor confirmado.
 */
export function EntradaNumero({ valor, min, max, entero = true, alCambiar, onBlur, ...resto }: Props) {
  const [texto, setTexto] = useState(String(valor));

  // Si el valor cambia desde afuera (p. ej. se agregó otra unidad desde el catálogo), se refleja.
  useEffect(() => {
    setTexto((actual) => (Number(actual) === valor ? actual : String(valor)));
  }, [valor]);

  const numero = texto.trim() === '' ? Number.NaN : Number(texto);
  const valido = Number.isFinite(numero) && numero >= min && numero <= max && (!entero || Number.isInteger(numero));

  return (
    <input
      {...resto}
      type="number"
      inputMode={entero ? 'numeric' : 'decimal'}
      min={min}
      max={max}
      value={texto}
      aria-invalid={valido ? undefined : true}
      onChange={(e) => {
        const nuevo = e.target.value;
        setTexto(nuevo);
        const n = nuevo.trim() === '' ? Number.NaN : Number(nuevo);
        if (Number.isFinite(n) && n >= min && n <= max && (!entero || Number.isInteger(n))) alCambiar(n);
      }}
      onBlur={(e) => {
        setTexto(String(valor));
        onBlur?.(e);
      }}
    />
  );
}
