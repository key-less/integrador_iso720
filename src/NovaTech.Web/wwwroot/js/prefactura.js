// Editor de prefactura: filas dinamicas, importes de referencia y avisos.
// Nada de esto es la regla definitiva: el servidor recalcula precios y valida descuento, credito y existencia.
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
    function redondear(n) { return Math.round(n * 100) / 100; }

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
            var conProducto = !!(opt && opt.value);
            var precio = conProducto ? parseFloat(opt.dataset.precio) : 0;
            // Sin permiso de inventario el servidor no envia la cantidad: solo si el producto tiene existencia.
            var conCantidad = conProducto && opt.dataset.stock !== undefined;
            var stock = conCantidad ? parseInt(opt.dataset.stock, 10) : 0;

            fila.querySelector(".col-precio").textContent = conProducto ? fmt(precio) : "-";

            // La existencia no bloquea: una prefactura es una cotizacion y se valida al emitir. Solo se avisa.
            var celdaStock = fila.querySelector(".col-stock");
            var falta = conCantidad ? cant > stock : conProducto && opt.dataset.disponible !== "true";
            if (!conProducto) celdaStock.textContent = "-";
            else if (conCantidad) celdaStock.textContent = stock + (falta ? " (insuficiente)" : "");
            else celdaStock.textContent = falta ? "Agotado" : "Disponible";
            celdaStock.classList.toggle("text-danger", falta);
            celdaStock.classList.toggle("fw-semibold", falta);

            var duplicado = conProducto && Array.prototype.some.call(tbody.rows, function (otra) {
                return otra !== fila && otra.querySelector(".sel-producto").value === opt.value;
            });
            var visible = erroresVisibles(fila);
            marcar(sel, !conProducto ? "Seleccione un producto" : duplicado ? "Producto repetido" : "", visible);
            marcar(fila.querySelector(".inp-cantidad"), cant < 1 ? "La cantidad mínima es 1" : "", visible);
            marcar(fila.querySelector(".inp-desc"), desc < 0 || desc > descuentoMax ? "Su rol permite hasta " + descuentoMax + " %" : "", visible);

            var bruto = redondear(precio * cant);
            var importe = bruto - redondear(bruto * desc / 100);
            fila.querySelector(".col-itbis").textContent = fmt(redondear(importe * itbis));
            fila.querySelector(".col-importe").textContent = fmt(importe);
            subtotal += importe;
        });

        var impuesto = redondear(subtotal * itbis);
        document.getElementById("tot-subtotal").textContent = fmt(subtotal);
        document.getElementById("tot-itbis").textContent = fmt(impuesto);
        document.getElementById("tot-total").textContent = fmt(subtotal + impuesto);
        return subtotal + impuesto;
    }

    function actualizarCliente() {
        var opt = cliente.options[cliente.selectedIndex];
        var conCliente = !!(opt && opt.value);
        var esCredito = metodo.value === valorCredito;

        document.getElementById("info-comprobante").textContent = conCliente ? "Se emitirá: " + opt.dataset.comprobante : "";
        document.getElementById("bloque-dias").style.display = esCredito ? "" : "none";

        var info = document.getElementById("info-credito");
        info.textContent = "";
        marcar(cliente, "");
        if (!esCredito || !conCliente) return;

        var disponible = parseFloat(opt.dataset.credito);
        info.textContent = "Crédito disponible: RD$ " + fmt(disponible) + (opt.dataset.vencidas === "1" ? " (tiene cuentas vencidas)" : "");
        if (opt.dataset.vencidas === "1") marcar(cliente, "El cliente tiene cuentas vencidas");
        else if (recalcular() > disponible) marcar(cliente, "El total supera el crédito disponible");
    }

    function agregar(inicial) {
        tbody.appendChild(plantilla.content.cloneNode(true));
        var fila = tbody.rows[tbody.rows.length - 1];
        if (inicial) {
            fila.querySelector(".sel-producto").value = String(inicial.p);
            fila.querySelector(".inp-cantidad").value = inicial.c;
            fila.querySelector(".inp-desc").value = inicial.d;
        }
        reindexar();
    }

    document.getElementById("agregar-linea").addEventListener("click", function () { agregar(); recalcular(); });
    tbody.addEventListener("click", function (e) {
        var boton = e.target.closest(".quitar-linea");
        if (!boton) return;
        boton.closest("tr").remove();
        reindexar(); recalcular(); actualizarCliente();
    });
    function alEditar(e) {
        var fila = e.target.closest("tr");
        if (fila) fila.dataset.tocada = "1";
        recalcular(); actualizarCliente();
    }
    form.addEventListener("input", alEditar);
    form.addEventListener("change", alEditar);

    form.addEventListener("submit", function (e) {
        form.dataset.enviado = "1";
        recalcular(); actualizarCliente();
        if (tbody.rows.length === 0) { e.preventDefault(); alert("Agregue al menos un producto."); return; }
        if (!form.checkValidity()) { e.preventDefault(); form.reportValidity(); return; }
        // Evita el doble clic sin deshabilitar el boton pulsado, cuyo valor ("accion") debe viajar en el envio.
        if (form.dataset.enviando === "1") { e.preventDefault(); return; }
        form.dataset.enviando = "1";
    });

    // Al editar una prefactura (o al volver con errores) se reconstruyen sus lineas; si no hay, se abre con una vacia.
    var iniciales = [];
    try { iniciales = JSON.parse(form.dataset.lineas || "[]"); } catch (ignorado) { iniciales = []; }
    if (iniciales.length) iniciales.forEach(agregar); else agregar();

    recalcular();
    actualizarCliente();
})();
