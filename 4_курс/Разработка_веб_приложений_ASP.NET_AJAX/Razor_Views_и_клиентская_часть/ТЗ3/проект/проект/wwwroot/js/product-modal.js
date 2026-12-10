// Модалка товара: Promise.all для деталей и отзывов (vanilla JS)

(function () {
  async function openProductModal(productId) {
    const modalEl = document.getElementById("productModal");
    const modalBody = document.getElementById("modalBody");
    if (!modalEl || !modalBody || typeof bootstrap === "undefined") return;

    modalBody.innerHTML =
      '<div class="text-center py-4"><div class="spinner-border text-primary" role="status"></div></div>';
    bootstrap.Modal.getOrCreateInstance(modalEl).show();

    try {
      const [detailsResp, reviewsResp] = await Promise.all([
        fetch("/Catalog/GetProductDetails?id=" + encodeURIComponent(productId)),
        fetch("/Catalog/GetProductReviews?id=" + encodeURIComponent(productId))
      ]);

      if (!detailsResp.ok) {
        throw new Error("Не удалось загрузить товар");
      }

      const product = await detailsResp.json();

      let reviews = [];
      try {
        if (reviewsResp.ok) {
          reviews = await reviewsResp.json();
        }
      } catch {
        // отзывы не загрузились — товар всё равно показываем
      }

      let html = "";
      if (product.imageUrl) {
        html +=
          '<img src="' +
          product.imageUrl +
          '" class="img-fluid mb-3 rounded" alt="" style="max-height:200px;object-fit:contain;" />';
      }
      html += "<h3>" + product.name + "</h3>";
      html += '<p class="fw-bold fs-4">' + product.price + "</p>";
      html += "<p>" + product.description + "</p>";
      html += "<hr><h5>Отзывы</h5>";

      if (reviews.length > 0) {
        html += '<ul class="list-group">';
        reviews.forEach(function (r) {
          html +=
            '<li class="list-group-item">' +
            "<strong>" +
            r.author +
            "</strong> (" +
            r.rating +
            "/5)<br>" +
            r.text +
            "</li>";
        });
        html += "</ul>";
      } else {
        html += '<p class="text-muted">Отзывов пока нет</p>';
      }

      modalBody.innerHTML = html;
    } catch (error) {
      console.error(error);
      modalBody.innerHTML =
        '<div class="alert alert-danger">Не удалось загрузить данные</div>';
    }
  }

  function bindProductCards() {
    const grid = document.getElementById("catalogGrid");
    if (!grid || grid.dataset.modalBound === "1") return;
    grid.dataset.modalBound = "1";

    grid.addEventListener("click", function (e) {
      const card = e.target.closest(".product-card");
      if (!card) return;
      if (e.target.closest(".add-to-cart")) return;

      const productId = card.dataset.productId;
      if (productId) openProductModal(productId);
    });

    grid.addEventListener("keydown", function (e) {
      if (e.key !== "Enter" && e.key !== " ") return;
      const card = e.target.closest(".product-card");
      if (!card) return;
      e.preventDefault();
      openProductModal(card.dataset.productId);
    });
  }

  document.addEventListener("DOMContentLoaded", bindProductCards);
})();
