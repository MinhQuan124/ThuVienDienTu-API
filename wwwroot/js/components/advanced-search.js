"use strict";

/*==========================================================
    ADVANCED SEARCH
    Production Version
==========================================================*/

class AdvancedSearch {

    constructor(options = {}) {

        this.options = Object.assign({
            searchPage: "/Books/Search",
            suggestionUrl: "/Books/Suggestion",
            debounce: 300,
            maxPageSize: 50
        }, options);

        this.history = [];
        this.abortController = null;
        this.suggestionTimers = new WeakMap();
        this.suggestionControllers = new WeakMap();

        this.cacheDom();
        this.loadHistory();
        this.restoreCache();
        this.restoreFromQueryString();
        this.bindEvents();
        this.initializeAutocomplete();
        this.registerKeyboardShortcut();
    }

    /*==========================================================
        DOM
    ==========================================================*/

    cacheDom() {

        this.form = document.getElementById("advancedSearchForm");

        this.btnApply = document.getElementById("btnApplyAdvancedSearch");
        this.btnReset = document.getElementById("btnResetAdvancedSearch");

        this.spinner = document.getElementById("advancedSpinner");
        this.validation = document.getElementById("advancedSearchValidation");

        // BASIC
        this.keyword = document.getElementById("advKeyword");
        this.mode = document.getElementById("advMode");
        this.sort = document.getElementById("advSort");
        this.pageSize = document.getElementById("advPageSize");

        // BOOK
        this.title = document.getElementById("advTitle");
        this.author = document.getElementById("advAuthor");
        this.publisher = document.getElementById("advPublisher");
        this.category = document.getElementById("advCategory");
        this.subject = document.getElementById("advSubject");
        this.isbn = document.getElementById("advIsbn");
        this.accession = document.getElementById("advAccession");
        this.ddc = document.getElementById("advDdc");
        this.callNumber = document.getElementById("advCallNumber");

        // YEAR
        this.fromYear = document.getElementById("advFromYear");
        this.toYear = document.getElementById("advToYear");

        // FILTER
        this.language = document.getElementById("advLanguage");
        this.documentType = document.getElementById("advDocumentType");
        this.status = document.getElementById("advStatus");

        // MARC
        this.marcTag = document.getElementById("advMarcTag");
        this.marcCode = document.getElementById("advMarcCode");
        this.marcValue = document.getElementById("advMarcValue");

        // Explicit mapping between query keys and DOM IDs
        this.controlMap = {
            keyword: this.keyword,
            mode: this.mode,
            sort: this.sort,
            title: this.title,
            author: this.author,
            publisher: this.publisher,
            categoryId: this.category,
            subject: this.subject,
            isbn: this.isbn,
            accessionNumber: this.accession,
            deweyCode: this.ddc,
            callNumber: this.callNumber,
            fromYear: this.fromYear,
            toYear: this.toYear,
            language: this.language,
            documentType: this.documentType,
            status: this.status,
            marcTag: this.marcTag,
            marcCode: this.marcCode,
            marcValue: this.marcValue,
            pageSize: this.pageSize
        };
    }

    /*==========================================================
        EVENTS
    ==========================================================*/

    bindEvents() {

        this.btnApply?.addEventListener("click", e => {
            e.preventDefault();
            this.search();
        });

        this.btnReset?.addEventListener("click", e => {
            e.preventDefault();
            this.reset();
        });

        this.form?.addEventListener("submit", e => {
            e.preventDefault();
            this.search();
        });
    }

    /*==========================================================
        COLLECT FORM
    ==========================================================*/

    collectForm() {

        const getText = control =>
            control?.value?.trim() ?? "";

        const getValue = control =>
            control?.value ?? "";

        const status = getValue(this.status);

        const pageSizeValue = Number(
            getValue(this.pageSize) || 20
        );

        const allowedPageSizes = [20, 50];

        const pageSize = allowedPageSizes.includes(pageSizeValue)
            ? Math.min(pageSizeValue, this.options.maxPageSize)
            : 20;

        return {

            keyword: getText(this.keyword),

            mode: getValue(this.mode) || "all",

            sort: getValue(this.sort) || "relevance",

            title: getText(this.title),

            author: getText(this.author),

            publisher: getText(this.publisher),

            categoryId: getValue(this.category),

            subject: getText(this.subject),

            isbn: getText(this.isbn),

            accessionNumber: getText(this.accession),

            deweyCode: getText(this.ddc),

            callNumber: getText(this.callNumber),

            fromYear: getValue(this.fromYear),

            toYear: getValue(this.toYear),

            language: getValue(this.language),

            documentType: getValue(this.documentType),

            available: status === "Available",

            onlyUnavailable: status === "Unavailable",

            marcTag: getText(this.marcTag),

            marcCode: getText(this.marcCode),

            marcValue: getText(this.marcValue),

            page: 1,

            pageSize: pageSize
        };
    }

    /*==========================================================
        VALIDATE
    ==========================================================*/

    validate(data) {

        this.hideValidation();

        const searchFields = [
            "keyword",
            "title",
            "author",
            "publisher",
            "categoryId",
            "subject",
            "isbn",
            "accessionNumber",
            "deweyCode",
            "callNumber",
            "fromYear",
            "toYear",
            "language",
            "documentType",
            "marcTag",
            "marcCode",
            "marcValue"
        ];

        const hasTextCondition = searchFields.some(key => {
            return String(data[key] ?? "").trim() !== "";
        });

        const hasStatusCondition =
            data.available || data.onlyUnavailable;

        if (!hasTextCondition && !hasStatusCondition) {

            this.showValidation(
                "Vui lòng nhập hoặc chọn ít nhất một điều kiện tìm kiếm."
            );

            return false;
        }

        // Validate year
        const fromYear = data.fromYear
            ? Number(data.fromYear)
            : null;

        const toYear = data.toYear
            ? Number(data.toYear)
            : null;

        if (
            (fromYear !== null &&
                (!Number.isInteger(fromYear) ||
                    fromYear < 1900 ||
                    fromYear > 2100)) ||
            (toYear !== null &&
                (!Number.isInteger(toYear) ||
                    toYear < 1900 ||
                    toYear > 2100))
        ) {

            this.showValidation(
                "Năm xuất bản phải nằm trong khoảng 1900 đến 2100."
            );

            return false;
        }

        if (
            fromYear !== null &&
            toYear !== null &&
            fromYear > toYear
        ) {

            this.showValidation(
                "Năm bắt đầu phải nhỏ hơn hoặc bằng năm kết thúc."
            );

            return false;
        }

        // Validate MARC tag
        if (
            data.marcTag &&
            !/^[0-9]{3}$/.test(data.marcTag)
        ) {

            this.showValidation(
                "Tag MARC phải gồm đúng 3 chữ số."
            );

            return false;
        }

        // Validate MARC subfield code
        if (
            data.marcCode &&
            !/^[a-z0-9]$/i.test(data.marcCode)
        ) {

            this.showValidation(
                "Mã Subfield MARC chỉ được gồm một ký tự."
            );

            return false;
        }

        // Validate MARC combination
        if (
            (data.marcCode || data.marcValue) &&
            !data.marcTag
        ) {

            this.showValidation(
                "Vui lòng nhập Tag MARC khi tìm theo Subfield hoặc giá trị MARC."
            );

            return false;
        }

        return true;
    }

    /*==========================================================
        VALIDATION UI
    ==========================================================*/

    showValidation(message) {

        if (!this.validation) return;

        this.validation.textContent = message;

        this.validation.classList.remove("d-none");
    }

    hideValidation() {

        if (!this.validation) return;

        this.validation.textContent = "";

        this.validation.classList.add("d-none");
    }

    /*==========================================================
        LOADING
    ==========================================================*/

    showLoading() {

        if (this.btnApply) {
            this.btnApply.disabled = true;
        }

        this.spinner?.classList.remove("d-none");
    }

    hideLoading() {

        if (this.btnApply) {
            this.btnApply.disabled = false;
        }

        this.spinner?.classList.add("d-none");
    }
    /*==========================================================
    RESET
==========================================================*/

    reset() {

        this.form?.reset();

        this.abortController?.abort();
        this.abortController = null;

        sessionStorage.removeItem("advanced_search_cache");

        this.hideSuggestion();

        this.hideValidation();

        this.clearFilterChip();

        this.hideLoading();

        // Reset default values
        if (this.mode) {
            this.mode.value = "all";
        }

        if (this.sort) {
            this.sort.value = "";
        }

        if (this.pageSize) {
            this.pageSize.value = "20";
        }

        // Hủy các request autocomplete đang chạy
        this.suggestionControllers = new WeakMap();

        // Xóa các timer autocomplete
        this.suggestionTimers = new WeakMap();
    }

    /*==========================================================
        SEARCH
    ==========================================================*/

    search() {

        const data = this.collectForm();

        if (!this.validate(data)) {
            return;
        }

        this.showLoading();

        this.saveHistory(data);

        this.saveCache(data);

        const params = new URLSearchParams();

        Object.entries(data).forEach(([key, value]) => {

            if (
                value !== "" &&
                value !== null &&
                value !== undefined &&
                value !== false
            ) {

                params.set(key, String(value));
            }
        });

        this.closeOffcanvas();

        const queryString = params.toString();

        window.location.href = queryString
            ? `${this.options.searchPage}?${queryString}`
            : this.options.searchPage;
    }

    /*==========================================================
        ACTIVE FILTER
    ==========================================================*/

    updateActiveFilters(data) {

        const container = document.getElementById(
            "activeSearchFilters"
        );

        if (!container) return;

        container.innerHTML = "";

        const labels = {
            keyword: "Từ khóa",
            title: "Nhan đề",
            author: "Tác giả",
            publisher: "Nhà xuất bản",
            categoryId: "Chuyên ngành",
            subject: "Chủ đề",
            isbn: "ISBN",
            accessionNumber: "Số ĐKCB",
            deweyCode: "DDC",
            callNumber: "Ký hiệu xếp giá",
            fromYear: "Từ năm",
            toYear: "Đến năm",
            language: "Ngôn ngữ",
            documentType: "Loại tài liệu",
            marcTag: "MARC Tag",
            marcCode: "MARC Subfield",
            marcValue: "Giá trị MARC"
        };

        const filters = Object.entries(labels)
            .filter(([key]) => {
                return String(data[key] ?? "").trim() !== "";
            })
            .map(([key, label]) => [
                key,
                data[key],
                label
            ]);

        if (data.available) {
            filters.push([
                "status",
                "Còn tài liệu",
                "Trạng thái"
            ]);
        }

        if (data.onlyUnavailable) {
            filters.push([
                "status",
                "Hết tài liệu",
                "Trạng thái"
            ]);
        }

        if (!filters.length) {

            container.classList.add("d-none");

            return;
        }

        filters.forEach(([key, value, customLabel]) => {

            const chip = document.createElement("span");

            chip.className = "search-filter-chip";

            const label = document.createElement("strong");

            label.textContent = customLabel || labels[key] || key;

            const content = document.createTextNode(
                `: ${value}`
            );

            chip.appendChild(label);
            chip.appendChild(content);

            container.appendChild(chip);
        });

        container.classList.remove("d-none");
    }

    /*==========================================================
        CLOSE OFFCANVAS
    ==========================================================*/

    closeOffcanvas() {

        const element = document.getElementById(
            "advancedSearchCanvas"
        );

        if (!element || !window.bootstrap?.Offcanvas) {
            return;
        }

        const canvas = window.bootstrap.Offcanvas.getInstance(element);

        canvas?.hide();
    }

    /*==========================================================
        SYNC SEARCH BAR
    ==========================================================*/

    syncSearchBar(data) {

        const keyword = document.getElementById(
            "librarySearchInput"
        );

        if (keyword && data.keyword !== undefined) {
            keyword.value = data.keyword;
        }

        const mode = document.getElementById(
            "searchMode"
        );

        if (mode && data.mode !== undefined) {
            mode.value = data.mode;
        }
    }

    /*==========================================================
        SEARCH HISTORY
    ==========================================================*/

    loadHistory() {

        try {

            const history = JSON.parse(
                localStorage.getItem("library_advanced_history") || "[]"
            );

            this.history = Array.isArray(history)
                ? history.filter(item =>
                    item &&
                    typeof item.keyword === "string"
                )
                : [];

        }
        catch {

            this.history = [];
        }
    }

    saveHistory(data) {

        const keyword = data.keyword?.trim();

        if (!keyword) return;

        this.history = this.history.filter(
            x => x.keyword.toLowerCase() !== keyword.toLowerCase()
        );

        this.history.unshift({

            keyword,

            created: new Date().toISOString()

        });

        this.history = this.history.slice(0, 10);

        try {

            localStorage.setItem(
                "library_advanced_history",
                JSON.stringify(this.history)
            );

        }
        catch (error) {

            console.warn(
                "Không thể lưu lịch sử tìm kiếm.",
                error
            );
        }
    }

    clearHistory() {

        this.history = [];

        try {
            localStorage.removeItem("library_advanced_history");
        }
        catch (error) {
            console.warn(error);
        }
    }

    /*==========================================================
        CONTROL MAPPING
    ==========================================================*/

    setControlValue(key, value) {

        const control = this.controlMap[key];

        if (!control || value === null || value === undefined) {
            return;
        }

        // Convert legacy query parameters
        if (key === "sort" && value === "relevance") {
            control.value = "";
            return;
        }

        control.value = String(value);
    }

    /*==========================================================
        RESTORE SEARCH FROM QUERY STRING
    ==========================================================*/

    restoreFromQueryString() {

        const params = new URLSearchParams(location.search);

        if (![...params.keys()].length) {
            return;
        }

        params.forEach((value, key) => {

            if (
                key === "available" ||
                key === "onlyUnavailable"
            ) {

                if (value.toLowerCase() === "true") {

                    if (this.status) {
                        this.status.value =
                            key === "available"
                                ? "Available"
                                : "Unavailable";
                    }
                }

                return;
            }

            this.setControlValue(key, value);
        });
    }
    /*==========================================================
    KEYBOARD
==========================================================*/

    registerKeyboardShortcut() {

        document.addEventListener("keydown", e => {

            // Ctrl + K: focus keyword
            if (
                e.ctrlKey &&
                e.key.toLowerCase() === "k"
            ) {

                e.preventDefault();

                this.keyword?.focus();
            }

            // Ctrl + Enter: search
            if (
                e.ctrlKey &&
                e.key === "Enter"
            ) {

                e.preventDefault();

                this.search();
            }

            // Escape: close offcanvas
            if (e.key === "Escape") {

                this.closeOffcanvas();
            }
        });
    }

    /*==========================================================
        CACHE
    ==========================================================*/

    saveCache(data) {

        try {

            sessionStorage.setItem(
                "advanced_search_cache",
                JSON.stringify(data)
            );

        }
        catch (error) {

            console.warn(
                "Không thể lưu bộ lọc tìm kiếm.",
                error
            );
        }
    }

    loadCache() {

        try {

            const data = sessionStorage.getItem(
                "advanced_search_cache"
            );

            return data ? JSON.parse(data) : null;

        }
        catch {

            return null;
        }
    }

    /*==========================================================
        RESTORE CACHE
    ==========================================================*/

    restoreCache() {

        const cache = this.loadCache();

        if (!cache || typeof cache !== "object") {
            return;
        }

        Object.entries(cache).forEach(([key, value]) => {

            if (
                key === "available" ||
                key === "onlyUnavailable"
            ) {

                if (value === true && this.status) {

                    this.status.value =
                        key === "available"
                            ? "Available"
                            : "Unavailable";
                }

                return;
            }

            this.setControlValue(key, value);
        });
    }

    /*==========================================================
        AUTOCOMPLETE
    ==========================================================*/

    initializeAutocomplete() {

        const controls = [
            this.author,
            this.publisher,
            this.subject,
            this.ddc
        ];

        controls.forEach(control => {

            if (!control) return;

            control.addEventListener(
                "input",
                this.debounce(e => {

                    const type = e.target.dataset.search;

                    const keyword = e.target.value;

                    this.loadSuggestion(
                        control,
                        type,
                        keyword
                    );

                }, this.options.debounce)
            );
        });

        document.addEventListener("click", e => {

            if (
                !e.target.closest(".library-autocomplete") &&
                !e.target.closest("[data-search]")
            ) {

                this.hideSuggestion();
            }
        });
    }

    /*==========================================================
        LOAD SUGGESTION
    ==========================================================*/

    async loadSuggestion(control, type, keyword) {

        if (
            !control ||
            !type ||
            !keyword ||
            keyword.trim().length < 2
        ) {

            this.cancelSuggestion(control);
            this.hideSuggestionForControl(control);

            return;
        }

        this.cancelSuggestion(control);

        const controller = new AbortController();

        this.suggestionControllers.set(
            control,
            controller
        );

        const requestedKeyword = keyword.trim();

        try {

            const params = new URLSearchParams({
                type: type,
                keyword: requestedKeyword
            });

            const response = await fetch(
                `${this.options.suggestionUrl}?${params.toString()}`,
                {
                    method: "GET",
                    headers: {
                        "Accept": "application/json"
                    },
                    signal: controller.signal
                }
            );

            if (!response.ok) {
                return;
            }

            const json = await response.json();

            // Bỏ qua request cũ
            if (
                this.suggestionControllers.get(control) !== controller
            ) {
                return;
            }

            // Bỏ qua kết quả nếu người dùng đã thay đổi từ khóa
            if (
                control.value.trim() !== requestedKeyword
            ) {
                return;
            }

            if (!Array.isArray(json)) {
                return;
            }

            this.renderSuggestion(control, json);
        }
        catch (error) {

            if (error.name !== "AbortError") {
                console.warn(
                    "Lỗi tải gợi ý tìm kiếm.",
                    error
                );
            }
        }
        finally {

            if (
                this.suggestionControllers.get(control) === controller
            ) {
                this.suggestionControllers.delete(control);
            }
        }
    }

    cancelSuggestion(control) {

        if (!control) return;

        const controller =
            this.suggestionControllers.get(control);

        if (controller) {
            controller.abort();
            this.suggestionControllers.delete(control);
        }
    }

    /*==========================================================
        RENDER SUGGESTION
    ==========================================================*/

    renderSuggestion(control, items) {

        this.hideSuggestionForControl(control);

        if (
            !control ||
            !Array.isArray(items) ||
            !items.length
        ) {
            return;
        }

        const dropdown = document.createElement("div");

        dropdown.className = "library-autocomplete";

        items.forEach(item => {

            const value = String(item ?? "").trim();

            if (!value) return;

            const button = document.createElement("button");

            button.type = "button";

            button.className = "autocomplete-item";

            button.textContent = value;

            button.addEventListener("click", () => {

                control.value = value;

                control.dispatchEvent(
                    new Event("change", { bubbles: true })
                );

                dropdown.remove();
            });

            dropdown.appendChild(button);
        });

        if (!dropdown.children.length) {
            return;
        }

        control.parentElement?.appendChild(dropdown);
    }

    /*==========================================================
        HIDE SUGGESTION
    ==========================================================*/

    hideSuggestion() {

        document
            .querySelectorAll(".library-autocomplete")
            .forEach(element => element.remove());
    }

    hideSuggestionForControl(control) {

        if (!control?.parentElement) return;

        control.parentElement
            .querySelectorAll(".library-autocomplete")
            .forEach(element => element.remove());
    }

    /*==========================================================
        DEBOUNCE
    ==========================================================*/

    debounce(fn, delay) {

        let timer = null;

        return (...args) => {

            clearTimeout(timer);

            timer = setTimeout(() => {

                fn.apply(this, args);

            }, delay);
        };
    }
    /*==========================================================
    EXPORT FILTER
==========================================================*/

    exportFilter() {

        return this.collectForm();
    }

    /*==========================================================
        IMPORT FILTER
    ==========================================================*/

    importFilter(data) {

        if (!data || typeof data !== "object") {
            return;
        }

        Object.entries(data).forEach(([key, value]) => {

            if (
                key === "available" ||
                key === "onlyUnavailable"
            ) {

                if (value === true && this.status) {

                    this.status.value =
                        key === "available"
                            ? "Available"
                            : "Unavailable";
                }

                return;
            }

            this.setControlValue(key, value);
        });
    }

    /*==========================================================
        CLEAR FILTER
    ==========================================================*/

    clearFilterChip() {

        const container = document.getElementById(
            "activeSearchFilters"
        );

        if (!container) return;

        container.innerHTML = "";

        container.classList.add("d-none");
    }

    /*==========================================================
        DESTROY
    ==========================================================*/

    destroy() {

        // Hủy các request autocomplete
        this.hideSuggestion();

        // Hủy request đang chạy
        this.abortController?.abort();

        this.abortController = null;

        // Hủy các request gợi ý đang chạy
        const controls = [
            this.author,
            this.publisher,
            this.subject,
            this.ddc
        ];

        controls.forEach(control => {
            this.cancelSuggestion(control);
        });

        this.clearFilterChip();

        this.hideValidation();

        this.hideLoading();
    }
}

/*==========================================================
    INITIALIZE
==========================================================*/

document.addEventListener("DOMContentLoaded", () => {

    const form = document.getElementById(
        "advancedSearchForm"
    );

    if (!form) {
        return;
    }

    // Tránh khởi tạo trùng instance
    if (window.advancedSearch instanceof AdvancedSearch) {
        return;
    }

    window.advancedSearch = new AdvancedSearch();

});