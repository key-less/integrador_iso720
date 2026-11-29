// El script se carga antes del formulario para cubrir el primer envío.
document.addEventListener("submit", function (event) {
    const mensaje = event.target.dataset.confirmarNota;
    if (mensaje && !window.confirm(mensaje)) event.preventDefault();
});
