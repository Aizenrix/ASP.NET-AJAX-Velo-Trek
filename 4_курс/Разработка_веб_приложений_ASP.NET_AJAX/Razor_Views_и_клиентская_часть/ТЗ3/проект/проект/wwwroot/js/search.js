// Live-поиск + бесконечная подгрузка (vanilla JS)

(function () {
  const input = document.getElementById("searchInput");
  const grid = document.getElementById("catalogGrid");
  const sentinel = document.getElementById("sentinel");
  const PAGE_SIZE = 6;

  if (!input || !grid) return;

  let timeoutId;
  let searchMode = false;
  let currentPage = parseInt(grid.dataset.page || "1", 10);
  let isLoading = false;
  let hasMore = grid.dataset.hasMore === "true";
  let observer = null;

  function categoryParam() {
    const cat = grid.dataset.category || "";
    return cat ? "&category=" + encodeURIComponent(cat) : "";
  }

  function countCards(html) {
    const tmp = document.createElement("div");
    tmp.innerHTML = html;
    return tmp.querySelectorAll(".product-card").length;
  }

  function bindCartButtons() {
    if (typeof window.bindAddToCartButtons === "function") {
      window.bindAddToCartButtons();
    }
  }

  async function searchProducts(query) {
    searchMode = true;
    hasMore = false;
    if (observer) observer.disconnect();

    grid.innerHTML =
      '<div class="col-12 text-center py-5">' +
      '<div class="spinner-border text-primary" role="status"></div>' +
      "</div>";

    try {
      const url = "/Catalog/Search?query=" + encodeURIComponent(query);
      const response = await fetch(url);
      if (!response.ok) {
        throw new Error("HTTP " + response.status);
      }

      const html = await response.text();
      if (!html.trim()) {
        grid.innerHTML =
          '<div class="col-12"><div class="alert alert-info">Ничего не найдено</div></div>';
      } else {
        grid.innerHTML = html;
        bindCartButtons();
      }
    } catch (error) {
      grid.innerHTML =
        '<div class="col-12"><div class="alert alert-danger">Ошибка поиска</div></div>';
      console.error(error);
    }
  }

  async function resetCatalog() {
    searchMode = false;
    currentPage = 1;
    isLoading = true;

    grid.innerHTML =
      '<div class="col-12 text-center py-5">' +
      '<div class="spinner-border text-primary" role="status"></div>' +
      "</div>";

    try {
      const url = "/Catalog/LoadMore?page=1" + categoryParam();
      const response = await fetch(url);
      if (!response.ok) throw new Error("HTTP " + response.status);
      const html = await response.text();

      if (!html.trim()) {
        grid.innerHTML =
          '<div class="col-12"><div class="alert alert-info">По выбранному фильтру товаров нет.</div></div>';
        hasMore = false;
      } else {
        grid.innerHTML = html;
        bindCartButtons();
        hasMore = countCards(html) >= PAGE_SIZE;
      }

      if (hasMore) setupObserver();
    } catch (error) {
      console.error(error);
      window.location.reload();
    } finally {
      isLoading = false;
    }
  }

  input.addEventListener("input", function () {
    clearTimeout(timeoutId);
    const query = input.value.trim();

    if (query.length < 2) {
      if (searchMode) {
        timeoutId = setTimeout(resetCatalog, 300);
      }
      return;
    }

    timeoutId = setTimeout(function () {
      searchProducts(query);
    }, 300);
  });

  async function loadMore() {
    if (isLoading || !hasMore || searchMode) return;
    isLoading = true;
    currentPage++;

    try {
      const url = "/Catalog/LoadMore?page=" + currentPage + categoryParam();
      const response = await fetch(url);
      if (!response.ok) throw new Error("HTTP " + response.status);
      const html = await response.text();
      const n = countCards(html);

      if (n > 0) {
        grid.insertAdjacentHTML("beforeend", html);
        bindCartButtons();
        if (n < PAGE_SIZE) {
          hasMore = false;
          if (observer) observer.disconnect();
        }
      } else {
        hasMore = false;
        if (observer) observer.disconnect();
      }
    } catch (error) {
      console.error(error);
      currentPage--;
    } finally {
      isLoading = false;
    }
  }

  function setupObserver() {
    if (!sentinel || searchMode) return;
    if (observer) observer.disconnect();

    observer = new IntersectionObserver(async function (entries) {
      if (entries[0].isIntersecting && !isLoading && hasMore && !searchMode) {
        await loadMore();
      }
    });

    observer.observe(sentinel);
  }

  if (hasMore) {
    setupObserver();
  }

  bindCartButtons();
})();
