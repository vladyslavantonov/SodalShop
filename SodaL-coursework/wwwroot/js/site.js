function addToCart(productId) {
    fetch('/Cart/Add?id=' + productId, {
        method: 'POST',
        headers: { 'X-CSRF-TOKEN': document.querySelector('meta[name="csrf-token"]').content }
    })
        .then(async response => {
            if (response.ok) return response.json();
            const message = response.headers.get('content-type')?.includes('text/plain')
                ? await response.text() : 'Не вдалося додати товар. Оновіть сторінку та спробуйте знову.';
            throw new Error(message);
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
        .catch(error => alert(error.message));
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
