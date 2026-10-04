function addToCart(productId) {
    fetch('/Cart/Add?id=' + productId, {
        method: 'POST'
    })
        .then(response => {
            if (response.ok) return response.json();
            throw new Error('Помилка');
        })
        .then(data => {
            // Оновлюємо ВСІ бейджі на сторінці (і в хедері, і в плаваючій кнопці)
            // Ми додали клас .cart-badge до плаваючої кнопки, і в хедері теж треба його знайти
            // Або просто шукаємо всі badges з bg-danger
            let badges = document.querySelectorAll('.badge.bg-danger');
            badges.forEach(b => {
                b.innerText = data.count;
                b.classList.remove('d-none');
            });

            // Показуємо повідомлення
            const toastElement = document.getElementById('liveToast');
            if (toastElement) {
                const toast = new bootstrap.Toast(toastElement);
                toast.show();
            }
        })
        .catch(error => console.error('Error:', error));
}

// При завантаженні сторінки теж оновлюємо всі бейджі
document.addEventListener("DOMContentLoaded", function () {
    fetch('/Cart/GetCartCount')
        .then(response => response.json())
        .then(count => {
            let badges = document.querySelectorAll('.badge.bg-danger');
            badges.forEach(b => b.innerText = count);
        });
});