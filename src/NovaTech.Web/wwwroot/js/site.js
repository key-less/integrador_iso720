$("#menu-toggle").click(function (e) {
    e.preventDefault();
    $("#wrapper").toggleClass("toggled");
});

$(document).on("click", "[data-imprimir]", function () { window.print(); });

// Confirmacion de acciones que no se pueden deshacer. Va aqui y no en un onclick: la CSP no permite scripts en linea.
$(document).on("submit", "form[data-confirmar]", function (e) {
    if (!window.confirm(this.dataset.confirmar)) e.preventDefault();
});
