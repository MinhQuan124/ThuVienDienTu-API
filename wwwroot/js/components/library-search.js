"use strict";

class LibrarySearch {
    constructor(options = {}) {
        this.options = Object.assign({
            searchUrl: "/Books/SearchAjax",
            debounce: 300,
            maxHistory: 10
        }, options);

        this.historyKey = "library-search-history";
        this.controller = null;
        this.debounceTimer = null;
        this.history = [];

        this.state = {
            mode: "all",
            keyword: "",
            selectedIndex: -1,
            loading: false,
            results: [],
            total: 0
        };

        this.cacheDom();

        if (!this.wrapper) {
            return;
        }

        this.restoreFromUrl();
        this.bindEvents();
        this.loadHistory();
    }

    /* ======================================================
     * DOM
     * ====================================================== */

    cacheDom() {
        this.wrapper = document.querySelector(
            ".library-search-wrapper"
        );

        if (!this.wrapper) return;

        this.input = document.getElementById(
            "librarySearchInput"
        );

        this.mode = document.getElementById(
            "searchMode"
        );

        this.modeText = document.getElementById(
            "searchTypeText"
        );

        this.modeButton = document.getElementById(
            "searchTypeButton"
        );

        this.modePopover = document.getElementById(
            "searchTypePopover"
        );

        this.panel = document.getElementById(
            "librarySearchPanel"
        );

        this.panelTitle = document.getElementById(
            "searchPanelTitle"
        );

        this.panelBody = document.getElementById(
            "searchPanelBody"
        );

        this.btnSearch = document.getElementById(
            "btnSearch"
        );

        this.btnAdvanced = document.getElementById(
            "btnAdvancedSearch"
        );

        this.btnClear = document.getElementById(
            "btnClearSearch"
        );

        this.btnClearHistory = document.getElementById(
            "btnClearHistory"
        );

        this.spinner = document.getElementById(
            "searchSpinner"
        );

        this.activeFilters = document.getElementById(
            "activeSearchFilters"
        );

        this.modeItems = this.wrapper.querySelectorAll(
            ".search-type-item"
        );

        this.searchLoading = document.getElementById(
            "searchLoading"
        );
    }

    /* ======================================================
     * RESTORE URL STATE
     * ====================================================== */

    restoreFromUrl() {
        const params = new URLSearchParams(
            window.location.search
        );

        const supportedModes = [
            "all",
            "title",
            "author",
            "subject",
            "keyword",
            "isbn",
            "accession",
            "ddc",
            "callnumber",
            "marc"
        ];

        const urlMode = (
            params.get("mode") ||
            this.mode?.value ||
            "all"
        ).trim().toLowerCase();

        this.state.mode = supportedModes.includes(urlMode)
            ? urlMode
            : "all";

        if (this.mode) {
            this.mode.value = this.state.mode;
        }

        const urlKeyword = params.get("keyword") || "";

        if (this.input && urlKeyword) {
            this.input.value = urlKeyword;
            this.state.keyword = urlKeyword;
            this.btnClear?.classList.remove("d-none");
        }

        this.modeItems.forEach(item => {
            const active =
                (item.dataset.mode || "all") === this.state.mode;

            item.classList.toggle("active", active);
        });

        const selectedItem = Array.from(this.modeItems).find(
            item => (item.dataset.mode || "all") === this.state.mode
        );

        if (selectedItem) {
            const title = selectedItem.querySelector("strong");

            if (title && this.modeText) {
                this.modeText.textContent =
                    title.textContent.trim();
            }

            if (this.input) {
                this.input.placeholder =
                    selectedItem.dataset.placeholder ||
                    "Tra cứu tài liệu...";
            }
        }
    }

    /* ======================================================
     * EVENTS
     * ====================================================== */

    bindEvents() {
        if (!this.wrapper) return;

        this.modeButton?.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();

            this.toggleSearchMode();
        });

        this.modeItems.forEach(item => {
            item.addEventListener("click", (e) => {
                e.preventDefault();

                this.changeSearchMode(item);
            });
        });

        this.input?.addEventListener("focus", () => {
            this.onFocus();
        });

        this.input?.addEventListener("input", () => {
            this.onInput();
        });

        this.input?.addEventListener("keydown", (e) => {
            this.onKeyDown(e);
        });

        this.btnSearch?.addEventListener("click", () => {
            this.goSearchPage();
        });

        this.btnClear?.addEventListener("click", () => {
            this.clear();
        });

        this.btnAdvanced?.addEventListener("click", () => {
            this.openAdvancedSearch();
        });

        this.btnClearHistory?.addEventListener("click", () => {
            this.clearHistory();
        });

        document.addEventListener("click", (e) => {
            this.onOutsideClick(e);
        });
    }

    /* ======================================================
     * SEARCH MODE
     * ====================================================== */

    toggleSearchMode() {
        const container = this.wrapper?.querySelector(
            ".library-search-type"
        );

        if (!container) return;

        const opened = container.classList.contains("open");

        document.querySelectorAll(
            ".library-search-type.open"
        ).forEach(element => {
            if (element !== container) {
                element.classList.remove("open");

                element.querySelector(
                    "#searchTypeButton"
                )?.setAttribute("aria-expanded", "false");

                element.querySelector(
                    "#searchTypePopover"
                )?.setAttribute("aria-hidden", "true");
            }
        });

        container.classList.toggle("open", !opened);

        this.modeButton?.setAttribute(
            "aria-expanded",
            String(!opened)
        );

        this.modePopover?.setAttribute(
            "aria-hidden",
            String(opened)
        );
    }

    /* ======================================================
     * CHANGE SEARCH MODE
     * ====================================================== */

    changeSearchMode(item) {
        if (!item) return;

        this.modeItems.forEach(element => {
            element.classList.remove("active");
        });

        item.classList.add("active");

        this.state.mode = item.dataset.mode || "all";

        if (this.mode) {
            this.mode.value = this.state.mode;
        }

        const title = item.querySelector("strong");

        if (title && this.modeText) {
            this.modeText.textContent =
                title.textContent.trim();
        }

        if (this.input) {
            this.input.placeholder =
                item.dataset.placeholder ||
                "Tra cứu tài liệu...";
        }

        const container = this.wrapper?.querySelector(
            ".library-search-type"
        );

        container?.classList.remove("open");

        this.modeButton?.setAttribute(
            "aria-expanded",
            "false"
        );

        this.modePopover?.setAttribute(
            "aria-hidden",
            "true"
        );

        const keyword = this.input?.value.trim() || "";

        if (keyword.length >= 2) {
            this.search();
        }

        this.input?.focus();
    }

    /* ======================================================
     * INPUT
     * ====================================================== */

    onFocus() {
        const keyword = this.input?.value.trim() || "";

        if (keyword.length >= 2) {
            this.search();
            return;
        }

        if (this.history.length > 0) {
            this.showHistory();
        }
    }

    onInput() {
        const keyword = this.input?.value.trim() || "";

        this.state.keyword = keyword;

        this.btnClear?.classList.toggle(
            "d-none",
            keyword.length === 0
        );

        if (keyword.length === 0) {
            clearTimeout(this.debounceTimer);
            this.cancelSearch();
            this.hideLoading();
            this.hidePanel();
            return;
        }

        if (keyword.length < 2) {
            clearTimeout(this.debounceTimer);
            this.cancelSearch();
            this.hideLoading();

            if (this.history.length > 0) {
                this.showHistory();
            } else {
                this.hidePanel();
            }

            return;
        }

        clearTimeout(this.debounceTimer);

        this.debounceTimer = setTimeout(() => {
            this.search();
        }, this.options.debounce);
    }

    /* ======================================================
     * SEARCH
     * ====================================================== */

    async search() {
        const keyword = this.input?.value.trim() || "";

        if (keyword.length < 2) return;

        this.state.keyword = keyword;

        this.cancelSearch();

        const requestController = new AbortController();

        this.controller = requestController;

        this.showLoading();
        this.showPanel();

        try {
            const params = new URLSearchParams({
                keyword: keyword,
                mode: this.state.mode,
                page: "1",
                pageSize: "10"
            });

            const response = await fetch(
                `${this.options.searchUrl}?${params.toString()}`,
                {
                    method: "GET",
                    signal: requestController.signal,
                    headers: {
                        "X-Requested-With": "XMLHttpRequest"
                    }
                }
            );

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }

            const json = await response.json();

            if (this.controller !== requestController) {
                return;
            }

            const payload = json?.data ?? json;

            let results = [];

            if (Array.isArray(payload)) {
                results = payload;
            } else if (Array.isArray(payload?.items)) {
                results = payload.items;
            } else if (Array.isArray(payload?.data)) {
                results = payload.data;
            }

            this.state.results = results;

            this.state.total = Number(
                json?.total ??
                json?.totalCount ??
                payload?.total ??
                payload?.totalCount ??
                results.length
            );

            this.renderResults();

            this.saveHistory(keyword);
        }
        catch (error) {
            if (error.name !== "AbortError") {
                console.error(
                    "Library search error:",
                    error
                );

                this.showEmpty(
                    "Có lỗi xảy ra khi tìm kiếm. Vui lòng thử lại."
                );
            }
        }
        finally {
            if (this.controller === requestController) {
                this.controller = null;
                this.hideLoading();
            }
        }
    }

    cancelSearch() {
        if (this.controller) {
            this.controller.abort();
            this.controller = null;
        }
    }

    /* ======================================================
     * GO SEARCH PAGE
     * ====================================================== */

    goSearchPage() {
        const keyword = this.input?.value.trim() || "";

        if (keyword.length < 2) {
            this.input?.focus();
            return;
        }

        this.saveHistory(keyword);

        const url =
            `/Books/Search?keyword=${encodeURIComponent(keyword)}` +
            `&mode=${encodeURIComponent(this.state.mode)}`;

        window.location.href = url;
    }

    /* ======================================================
     * HISTORY
     * ====================================================== */

    loadHistory() {
        try {
            const json = localStorage.getItem(
                this.historyKey
            );

            const data = json ? JSON.parse(json) : [];

            this.history = Array.isArray(data)
                ? data.filter(item => typeof item === "string")
                : [];
        }
        catch (error) {
            console.warn(
                "Không thể đọc lịch sử tìm kiếm:",
                error
            );

            this.history = [];
        }

        this.toggleClearHistoryButton();
    }

    saveHistory(keyword) {
        keyword = String(keyword || "").trim();

        if (keyword.length < 2) return;

        this.history = this.history.filter(item =>
            item.toLowerCase() !== keyword.toLowerCase()
        );

        this.history.unshift(keyword);

        this.history = this.history.slice(
            0,
            this.options.maxHistory
        );

        try {
            localStorage.setItem(
                this.historyKey,
                JSON.stringify(this.history)
            );
        }
        catch (error) {
            console.warn(
                "Không thể lưu lịch sử tìm kiếm:",
                error
            );
        }

        this.toggleClearHistoryButton();
    }

    clearHistory() {
        this.history = [];

        try {
            localStorage.removeItem(this.historyKey);
        }
        catch (error) {
            console.warn(error);
        }

        const list = document.getElementById(
            "searchSuggestionList"
        );

        if (list) {
            list.innerHTML = `
                <div class="search-empty">
                    <i class="bi bi-clock-history"></i>
                    <div>Chưa có lịch sử tìm kiếm.</div>
                </div>
            `;
        }

        this.toggleClearHistoryButton();
    }

    removeHistory(keyword) {
        this.history = this.history.filter(
            item => item !== keyword
        );

        try {
            if (this.history.length > 0) {
                localStorage.setItem(
                    this.historyKey,
                    JSON.stringify(this.history)
                );
            } else {
                localStorage.removeItem(this.historyKey);
            }
        }
        catch (error) {
            console.warn(error);
        }

        this.toggleClearHistoryButton();
        this.renderHistory();
    }

    toggleClearHistoryButton() {
        this.btnClearHistory?.classList.toggle(
            "d-none",
            this.history.length === 0
        );
    }

    /* ======================================================
     * HISTORY UI
     * ====================================================== */

    showHistory() {
        if (!this.panelTitle || !this.panelBody) {
            return;
        }

        this.panelTitle.innerHTML = `
            <i class="bi bi-clock-history me-2"></i>
            Tìm kiếm gần đây
        `;

        const empty = this.panelBody.querySelector(
            ".search-empty"
        );

        if (empty) {
            empty.style.display = "none";
        }

        this.renderHistory();

        if (this.history.length > 0) {
            this.showPanel();
        } else {
            this.hidePanel();
        }
    }

    renderHistory() {
        const list = document.getElementById(
            "searchSuggestionList"
        );

        if (!list) return;

        if (!this.history.length) {
            list.innerHTML = `
                <div class="search-empty">
                    <i class="bi bi-clock-history"></i>
                    <div>Chưa có lịch sử tìm kiếm.</div>
                </div>
            `;

            return;
        }

        list.innerHTML = this.history.map(keyword => `
            <div
                class="history-item"
                data-keyword="${this.escapeHtml(keyword)}">

                <div class="history-left">
                    <i class="bi bi-clock-history"></i>
                    <span>${this.escapeHtml(keyword)}</span>
                </div>

                <button
                    type="button"
                    class="history-remove"
                    data-remove="${encodeURIComponent(keyword)}"
                    title="Xóa lịch sử">

                    <i class="bi bi-x"></i>
                </button>
            </div>
        `).join("");

        // Chọn lịch sử
        list.querySelectorAll(".history-item").forEach(item => {
            item.addEventListener("click", (e) => {
                if (e.target.closest(".history-remove")) {
                    return;
                }

                const keyword = item.dataset.keyword || "";

                if (!this.input) return;

                this.input.value = keyword;
                this.state.keyword = keyword;

                this.btnClear?.classList.remove("d-none");

                this.search();
            });
        });

        // Xóa từng lịch sử
        list.querySelectorAll(".history-remove").forEach(btn => {
            btn.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();

                try {
                    const keyword = decodeURIComponent(
                        btn.dataset.remove || ""
                    );

                    this.removeHistory(keyword);
                }
                catch (error) {
                    console.warn(error);
                }
            });
        });
    }

    /* ======================================================
* RENDER RESULTS
* ====================================================== */

    renderResults() {
        if (this.panelTitle) {
            this.panelTitle.innerHTML = `
                <i class="bi bi-search me-2"></i>
                Kết quả tìm kiếm
                <span class="badge bg-primary ms-2">
                    ${this.escapeHtml(this.state.total)}
                </span>
            `;
        }

        const list = document.getElementById(
            "searchSuggestionList"
        );

        if (!list) return;

        if (!this.state.results.length) {
            this.showEmpty("Không tìm thấy tài liệu.");
            return;
        }

        let html = "";

        // Nút xem tất cả
        if (this.state.total > this.state.results.length) {
            html += `
                <div class="search-view-all">
                    <button
                        type="button"
                        id="btnViewAllResults"
                        class="btn btn-primary w-100">

                        Xem tất cả ${this.escapeHtml(this.state.total)} kết quả

                        <i class="bi bi-arrow-right ms-2"></i>
                    </button>
                </div>
            `;
        }

        // Danh sách tài liệu
        this.state.results.forEach(book => {
            html += this.renderBook(book);
        });

        list.innerHTML = html;

        this.bindResultEvents();

        document.getElementById(
            "btnViewAllResults"
        )?.addEventListener("click", () => {
            this.goSearchPage();
        });
    }

    /* ======================================================
     * RENDER BOOK
     * ====================================================== */

    renderBook(book) {
        const quantity = Number(book.quantity ?? 0);

        const available = quantity > 0;

        const id = this.escapeHtml(book.id ?? "");

        const title = this.escapeHtml(
            book.title || "Chưa có tiêu đề"
        );

        const author = this.escapeHtml(
            book.author || "Chưa cập nhật"
        );

        const category = this.escapeHtml(
            book.category || "Chưa phân loại"
        );

        const isbn = this.escapeHtml(
            book.isbn || "-"
        );

        const deweyCode = this.escapeHtml(
            book.deweyCode || "-"
        );

        const accessionNumber = this.escapeHtml(
            book.accessionNumber || "-"
        );

        const views = this.escapeHtml(
            book.views ?? 0
        );

        const image = this.safeImageUrl(book.image);

        return `
            <div
                class="library-search-result"
                data-id="${id}">

                <div class="search-book-image">
                    <img
                        src="${image}"
                        loading="lazy"
                        onerror="this.onerror=null;this.src='/images/no-image.png'"
                        alt="${title}">
                </div>

                <div class="search-book-content">

                    <div class="search-book-title">
                        ${title}
                    </div>

                    <div class="search-book-author">
                        <i class="bi bi-person"></i>
                        ${author}
                    </div>

                    <div class="search-book-category">
                        <i class="bi bi-bookmark"></i>
                        ${category}
                    </div>

                    <div class="search-book-meta">

                        <span>
                            <strong>ISBN:</strong>
                            ${isbn}
                        </span>

                        <span>
                            <strong>DDC:</strong>
                            ${deweyCode}
                        </span>

                        <span>
                            <strong>ĐKCB:</strong>
                            ${accessionNumber}
                        </span>

                    </div>

                    <div class="search-book-footer">

                        <span>
                            <i class="bi bi-eye"></i>
                            ${views}
                        </span>

                        <span class="${available
                ? "text-success"
                : "text-danger"}">

                            <i class="bi ${available
                ? "bi-check-circle-fill"
                : "bi-x-circle-fill"}"></i>

                            ${available
                ? `Còn ${this.escapeHtml(quantity)} bản`
                : "Hết sách"}

                        </span>

                    </div>

                </div>
            </div>
        `;
    }

    /* ======================================================
     * RESULT EVENTS
     * ====================================================== */

    bindResultEvents() {
        document.querySelectorAll(
            ".library-search-result"
        ).forEach(item => {
            item.addEventListener("click", (e) => {
                if (e.target.closest("button")) {
                    return;
                }

                const id = item.dataset.id;

                if (!id) return;

                window.location.href =
                    `/Books/Details/${encodeURIComponent(id)}`;
            });
        });
    }

    /* ======================================================
     * EMPTY
     * ====================================================== */

    showEmpty(message) {
        const list = document.getElementById(
            "searchSuggestionList"
        );

        if (!list) return;

        list.innerHTML = `
            <div class="search-empty">
                <i class="bi bi-search fs-2 text-secondary"></i>

                <div class="mt-2">
                    ${this.escapeHtml(message)}
                </div>
            </div>
        `;
    }

    /* ======================================================
     * LOADING
     * ====================================================== */

    showLoading() {
        this.state.loading = true;

        // Chỉ dùng spinner trong nút tìm kiếm; không đổi placeholder
        // để tránh dòng "Đang tìm kiếm..." xuất hiện sai vị trí.
        this.spinner?.classList.remove("d-none");
        this.btnSearch?.setAttribute("disabled", "disabled");
        this.wrapper?.classList.add("loading");
        this.input?.setAttribute("aria-busy", "true");

        // Tránh hiển thị đồng thời một loading riêng trong panel.
        this.searchLoading?.classList.add("d-none");

        // Ẩn thông báo rỗng mặc định nằm ngoài danh sách gợi ý.
        const panelEmpty = this.panelBody?.querySelector(
            ":scope > .search-empty"
        );

        if (panelEmpty) {
            panelEmpty.style.display = "none";
        }

        if (this.panelTitle) {
            this.panelTitle.innerHTML = `
                <i class="bi bi-search me-2"></i>
                Kết quả tìm kiếm
            `;
        }

        const list = document.getElementById(
            "searchSuggestionList"
        );

        if (list) {
            list.innerHTML = `
                <div class="search-loading-state"
                     role="status"
                     aria-live="polite"
                     style="display:flex;align-items:center;justify-content:center;gap:10px;min-height:64px;padding:16px;color:#64748b;font-size:14px;">
                    <span class="spinner-border spinner-border-sm text-primary"
                          aria-hidden="true"></span>
                    <span>Đang tìm kiếm tài liệu...</span>
                </div>
            `;
        }

        this.showPanel();
    }

    hideLoading() {
        this.state.loading = false;

        this.spinner?.classList.add("d-none");
        this.btnSearch?.removeAttribute("disabled");
        this.wrapper?.classList.remove("loading");
        this.input?.removeAttribute("aria-busy");

        // Không thay đổi placeholder của ô tìm kiếm.
        this.searchLoading?.classList.add("d-none");
    }

    /* ======================================================
* PANEL
* ====================================================== */

    showPanel() {
        if (!this.panel) return;

        this.panel.hidden = false;

        requestAnimationFrame(() => {
            this.panel?.classList.add("show");
        });
    }

    hidePanel() {
        if (!this.panel) return;

        this.panel.classList.remove("show");

        setTimeout(() => {
            if (!this.panel?.classList.contains("show")) {
                this.panel.hidden = true;
            }
        }, 180);
    }

    /* ======================================================
     * CLEAR
     * ====================================================== */

    clear() {
        clearTimeout(this.debounceTimer);

        this.cancelSearch();

        if (this.input) {
            this.input.value = "";
        }

        this.state.keyword = "";
        this.state.results = [];
        this.state.total = 0;
        this.state.selectedIndex = -1;

        this.hideLoading();

        this.btnClear?.classList.add("d-none");

        this.wrapper
            ?.querySelector(".library-search-type")
            ?.classList.remove("open");

        this.modeButton?.setAttribute(
            "aria-expanded",
            "false"
        );

        this.modePopover?.setAttribute(
            "aria-hidden",
            "true"
        );

        this.hidePanel();

        if (this.panelTitle) {
            this.panelTitle.innerHTML = `
                <i class="bi bi-clock-history me-2"></i>
                Tìm kiếm gần đây
            `;
        }

        const list = document.getElementById(
            "searchSuggestionList"
        );

        if (list) {
            list.innerHTML = "";
        }

        const empty = this.panelBody?.querySelector(
            ".search-empty"
        );

        if (empty) {
            empty.style.display = "";
        }

        this.input?.focus();
    }

    /* ======================================================
     * DEBOUNCE
     * ====================================================== */

    debounce(fn, delay) {
        let timer;

        return (...args) => {
            clearTimeout(timer);

            timer = setTimeout(() => {
                fn.apply(this, args);
            }, delay);
        };
    }

    /* ======================================================
     * HTML ESCAPE
     * ====================================================== */

    escapeHtml(value) {
        return String(value ?? "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#039;");
    }

    /* ======================================================
     * IMAGE URL
     * ====================================================== */

    safeImageUrl(value) {
        const fallback = "/images/no-image.png";

        if (!value || typeof value !== "string") {
            return fallback;
        }

        const url = value.trim();

        // Chặn javascript:, data:, vbscript:...
        if (/^(javascript|data|vbscript):/i.test(url)) {
            return fallback;
        }

        // Cho phép đường dẫn tương đối
        if (
            url.startsWith("/") &&
            !url.startsWith("//")
        ) {
            return this.escapeHtml(url);
        }

        // Cho phép URL HTTP/HTTPS
        try {
            const parsed = new URL(
                url,
                window.location.origin
            );

            if (
                parsed.protocol === "http:" ||
                parsed.protocol === "https:"
            ) {
                return this.escapeHtml(parsed.href);
            }
        }
        catch (error) {
            return fallback;
        }

        return fallback;
    }

    /* ======================================================
     * OUTSIDE CLICK
     * ====================================================== */

    onOutsideClick(e) {
        if (!this.wrapper) return;

        if (!this.wrapper.contains(e.target)) {
            this.hidePanel();

            this.wrapper
                .querySelector(".library-search-type")
                ?.classList.remove("open");

            this.modeButton?.setAttribute(
                "aria-expanded",
                "false"
            );

            this.modePopover?.setAttribute(
                "aria-hidden",
                "true"
            );
        }
    }

    /* ======================================================
     * ADVANCED SEARCH
     * ====================================================== */

    openAdvancedSearch() {
        const element = document.getElementById(
            "advancedSearchCanvas"
        );

        if (!element) {
            console.warn(
                "Không tìm thấy advancedSearchCanvas."
            );

            return;
        }

        if (!window.bootstrap?.Offcanvas) {
            console.error(
                "Bootstrap Offcanvas chưa được tải."
            );

            return;
        }

        window.bootstrap.Offcanvas
            .getOrCreateInstance(element)
            .show();
    }

    /* ======================================================
     * KEYBOARD
     * ====================================================== */

    onKeyDown(e) {
        switch (e.key) {
            case "Escape": {
                this.hidePanel();

                this.wrapper
                    ?.querySelector(".library-search-type")
                    ?.classList.remove("open");

                this.modeButton?.setAttribute(
                    "aria-expanded",
                    "false"
                );

                this.modePopover?.setAttribute(
                    "aria-hidden",
                    "true"
                );

                break;
            }

            case "Enter": {
                e.preventDefault();

                this.goSearchPage();

                break;
            }
        }
    }
}

/* ======================================================
 * INIT
 * ====================================================== */

document.addEventListener(
    "DOMContentLoaded",
    () => {
        if (!window.librarySearchInstance) {
            window.librarySearchInstance = new LibrarySearch();
        }
    }
);