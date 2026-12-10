// Глобальный скрипт: бейдж корзины + подсветка фильтров (vanilla JS)

document.addEventListener("DOMContentLoaded", async function () {
  // Обновление счётчика корзины при загрузке любой страницы
  try {
    const response = await fetch("/Catalog/GetCartCount");
    const data = await response.json();
    const badge = document.getElementById("cartBadge");
    if (badge) {
      badge.textContent = data.count > 0 ? data.count : "0";
    }
  } catch (error) {
    console.error("Не удалось получить количество товаров:", error);
  }

  // Визуальная подсветка фильтра категорий
  var filters = document.querySelectorAll("#tagFilters .filter-tag");
  filters.forEach(function (tag) {
    tag.addEventListener("click", function () {
      filters.forEach(function (t) {
        t.classList.remove("btn-primary", "active");
        t.classList.add("btn-outline-secondary");
      });
      tag.classList.remove("btn-outline-secondary");
      tag.classList.add("btn-primary", "active");
    });
  });
});
