// Bundling/minification: см. bundleconfig.json и BuildBundlerMinifier

document.addEventListener("DOMContentLoaded", function () {
  // Визуальная подсветка фильтра без ожидания полной перерисовки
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
