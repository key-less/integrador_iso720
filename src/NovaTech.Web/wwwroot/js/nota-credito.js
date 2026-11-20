// Formulario de nota de credito: las cantidades solo aplican a la devolucion parcial.
(function () {
    "use strict";

    var form = document.getElementById("form-nota");
    if (!form) return;

    var total = document.getElementById("alcance-total");
    var parcial = document.getElementById("alcance-parcial");
    var bloque = document.getElementById("bloque-lineas");

    function actualizar() {
        bloque.hidden = total.checked;
    }

    total.addEventListener("change", actualizar);
    parcial.addEventListener("change", actualizar);
    actualizar();

    form.addEventListener("submit", function (e) {
        var boton = form.querySelector("[data-confirmar-envio]");
        if (boton && !window.confirm(boton.dataset.confirmarEnvio)) e.preventDefault();
    });
})();
