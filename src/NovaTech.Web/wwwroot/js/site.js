$("#menu-toggle").click(function (e) {
    e.preventDefault();
    $("#wrapper").toggleClass("toggled");
});

$(document).on("click", "[data-imprimir]", function () { window.print(); });
