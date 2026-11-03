// Formulario de venta: filas dinamicas, vista previa de importes y validaciones de cliente.
// Estas validaciones mejoran la experiencia; el servidor repite TODAS (existencia, descuento, credito).
(function () {
    "use strict";

    var form = document.getElementById("form-venta");
    if (!form) return;

    var tbody = form.querySelector("#tabla-lineas tbody");
    var plantilla = document.getElementById("plantilla-linea");
    var itbis = parseFloat(form.dataset.itbis);
    var descuentoMax = parseFloat(form.dataset.descuentoMax);
    var metodo = document.getElementById("MetodoPago");
    var cliente = document.getElementById("ClienteId");
    var valorCredito = form.dataset.credito;

    function fmt(n) { return n.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 }); }

    function reindexar() {
        Array.prototype.forEach.call(tbody.rows, function (fila, i) {
            Array.prototype.forEach.call(fila.querySelectorAll("[data-campo]"), function (campo) {
                campo.name = "Lineas[" + i + "]." + campo.dataset.campo;
            });
        });
    }

    // La regla se aplica siempre (setCustomValidity bloquea el envio), pero el borde rojo solo aparece
    // cuando el usuario ya trabajo esa fila o intento enviar: un formulario recien abierto no muestra errores.
    function marcar(campo, mensaje, visible) {
        campo.setCustomValidity(mensaje || "");
        campo.classList.toggle("is-invalid", !!mensaje && visible !== false);
        campo.title = mensaje || "";
    }

    function erroresVisibles(fila) {
        return form.dataset.enviado === "1" || (!!fila && fila.dataset.tocada === "1");
    }

    function recalcular() {
        var subtotal = 0;
        Array.prototype.forEach.call(tbody.rows, function (fila) {
            var sel = fila.querySelector(".sel-producto");
            var opt = sel.options[sel.selectedIndex];
            var cant = parseInt(fila.querySelector(".inp-cantidad").value, 10) || 0;
            var desc = parseFloat(fila.querySelector(".inp-desc").value) || 0;
            var precio = opt && opt.dataset.precio ? parseFloat(opt.dataset.precio) : 0;
            var stock = opt && opt.dataset.stock ? parseInt(opt.dataset.stock, 10) : 0;

            fila.querySelector(".col-precio").textContent = precio ? fmt(precio) : "-";
            fila.querySelector(".col-stock").textContent = opt && opt.value ? stock : "-";

            var duplicado = opt && opt.value && Array.prototype.some.call(tbody.rows, function (otra) {
                return otra !== fila && otra.querySelector(".sel-producto").value === opt.value;
            });
            var visible = erroresVisibles(fila);
            var conProducto = !!(opt && opt.value);
            marcar(sel, !conProducto ? "Seleccione un producto" : duplicado ? "Producto repetido" : "", visible);
            marcar(fila.querySelector(".inp-cantidad"), cant < 1 ? "La cantidad mínima es 1" : conProducto && cant > stock ? "Supera la existencia (" + stock + ")" : "", visible);
            marcar(fila.querySelector(".inp-desc"), desc < 0 || desc > descuentoMax ? "Su rol permite hasta " + descuentoMax + " %" : "", visible);

            var bruto = precio * cant;
            var importe = bruto - Math.round(bruto * desc) / 100;
            fila.querySelector(".col-importe").textContent = fmt(importe);
            subtotal += importe;
        });

        var impuesto = Math.round(subtotal * itbis * 100) / 100;
        document.getElementById("tot-subtotal").textContent = fmt(subtotal);
        document.getElementById("tot-itbis").textContent = fmt(impuesto);
        document.getElementById("tot-total").textContent = fmt(subtotal + impuesto);
        return subtotal + impuesto;
    }

    function actualizarCredito() {
        var esCredito = metodo.value === valorCredito;
        document.getElementById("bloque-dias").style.display = esCredito ? "" : "none";
        var info = document.getElementById("info-credito");
        var opt = cliente.options[cliente.selectedIndex];
        info.textContent = "";
        marcar(cliente, "");
        if (!esCredito || !opt || !opt.value) return;
        var disponible = parseFloat(opt.dataset.credito);
        info.textContent = "Crédito disponible: RD$ " + fmt(disponible) + (opt.dataset.vencidas === "1" ? " (tiene cuentas vencidas)" : "");
        if (opt.dataset.vencidas === "1") marcar(cliente, "El cliente tiene cuentas vencidas");
        else if (recalcular() > disponible) marcar(cliente, "El total supera el crédito disponible");
    }

    function agregar() {
        tbody.appendChild(plantilla.content.cloneNode(true));
        reindexar();
        recalcular();
    }

    document.getElementById("agregar-linea").addEventListener("click", agregar);
    tbody.addEventListener("click", function (e) {
        var boton = e.target.closest(".quitar-linea");
        if (!boton) return;
        boton.closest("tr").remove();
        reindexar(); recalcular(); actualizarCredito();
    });
    function alEditar(e) {
        var fila = e.target.closest("tr");
        if (fila) fila.dataset.tocada = "1";
        recalcular(); actualizarCredito();
    }
    form.addEventListener("input", alEditar);
    form.addEventListener("change", alEditar);

    form.addEventListener("submit", function (e) {
        form.dataset.enviado = "1";
        recalcular(); actualizarCredito();
        if (tbody.rows.length === 0) { e.preventDefault(); alert("Agregue al menos un producto."); return; }
        if (!form.checkValidity()) { e.preventDefault(); form.reportValidity(); return; }
        // Evita el doble clic: la clave de operacion tambien protege en el servidor.
        document.getElementById("btn-registrar").disabled = true;
    });

    agregar();
    actualizarCredito();
})();
