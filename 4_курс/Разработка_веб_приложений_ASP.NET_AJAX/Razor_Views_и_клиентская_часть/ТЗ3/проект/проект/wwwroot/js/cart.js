// Добавление в корзину через AJAX + toast (vanilla JS)

(function () {
  function showCartToast(productName) {
    const toastEl = document.getElementById("cartToast");
    const toastText = document.getElementById("cartToastText");
    if (!toastEl || !toastText || typeof bootstrap === "undefined") return;

    toastText.textContent =
      "Товар «" + productName + "» добавлен в корзину";
    const toast = bootstrap.Toast.getOrCreateInstance(toastEl, { delay: 3000 });
    toast.show();
  }

  async function addToCart(productId, button) {
    const originalText = button.textContent;
    button.disabled = true;
    button.innerHTML =
      '<span class="spinner-border spinner-border-sm" role="status"></span> Добавление...';

    try {
      const response = await fetch("/Catalog/AddToCart", {
        method: "POST",
        headers: {
          "Content-Type": "application/x-www-form-urlencoded"
        },
        body: "id=" + encodeURIComponent(productId)
      });

      if (!response.ok) {
        throw new Error("HTTP " + response.status);
      }

      const data = await response.json();

      if (data.success) {
        const badge = document.getElementById("cartBadge");
        if (badge) {
          badge.textContent = data.cartCount;
        }

        showCartToast(data.productName);

        button.innerHTML = "Добавлено ✓";
        button.classList.remove("btn-primary");
        button.classList.add("btn-success");

        setTimeout(function () {
          button.textContent = originalText;
          button.classList.remove("btn-success");
          button.classList.add("btn-primary");
          button.disabled = false;
        }, 2000);
      } else {
        alert("Ошибка: " + data.message);
        button.textContent = originalText;
        button.disabled = false;
      }
    } catch (error) {
      console.error(error);
      button.textContent = "Ошибка";
      button.disabled = false;
      setTimeout(function () {
        button.textContent = originalText;
      }, 2000);
    }
  }

  function bindAddToCartButtons() {
    const buttons = document.querySelectorAll(".add-to-cart");
    buttons.forEach(function (btn) {
      if (btn.dataset.bound === "1") return;
      btn.dataset.bound = "1";

      btn.addEventListener("click", function (e) {
        e.preventDefault();
        e.stopPropagation();
        const productId = this.dataset.productId;
        addToCart(productId, this);
      });
    });
  }

  window.bindAddToCartButtons = bindAddToCartButtons;

  document.addEventListener("DOMContentLoaded", bindAddToCartButtons);
})();
