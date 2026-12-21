
"use strict";

/* ===========================================================
   BOOK SEARCH - ADMIN
   - Hỗ trợ 3 bộ lọc tình trạng tài liệu
   - Giữ từ khóa và các điều kiện tìm kiếm trên URL
   - Khôi phục trạng thái checkbox sau khi tải trang
   - Năm xuất bản, sắp xếp, phân trang GET
   - Reset bộ lọc nhưng không xóa từ khóa
=========================================================== */

class BookSearch {
    constructor() {
        this.cacheDom();
        this.isNavigating = false;
        this.loadingElement = null;

        this.bindEvents();
        this.restoreState();
        this.hideLoading();
    }

    cacheDom() {
        this.filterAvailable = document.getElementById("filterAvailable");
        this.filterUnavailable = document.getElementById("filterUnavailable");
        this.filterOnline = document.getElementById("filterOnline");

        this.fromYear = document.getElementById("fromYear");
        this.toYear = document.getElementById("toYear");
        this.sort = document.getElementById("sort");

        this.btnApply = document.getElementById("btnApplyFilter");
        this.btnReset = document.getElementById("btnResetFilter");

        this.keyword = document.getElementById("librarySearchInput");
        this.searchMode = document.getElementById("searchMode");
    }

    bindEvents() {
        this.btnApply?.addEventListener("click", event => {
            event.preventDefault();
            this.applyFilter();
        });

        this.btnReset?.addEventListener("click", event => {
            event.preventDefault();
            this.resetFilter();
        });

        // Còn bản và hết bản loại trừ lẫn nhau.
        this.filterAvailable?.addEventListener("change", () => {
            if (this.filterAvailable.checked && this.filterUnavailable) {
                this.filterUnavailable.checked = false;
            }
        });

        this.filterUnavailable?.addEventListener("change", () => {
            if (this.filterUnavailable.checked && this.filterAvailable) {
                this.filterAvailable.checked = false;
            }
        });

        // Không chặn Enter của tìm kiếm nhanh khi không có bộ lọc.
        this.keyword?.addEventListener("keydown", event => {
            if (event.key !== "Enter" || !this.hasResultFilters()) {
                return;
            }

            event.preventDefault();
            this.applyFilter();
        });

        const filterForm = this.btnApply?.closest("form");

        filterForm?.addEventListener("submit", event => {
            event.preventDefault();
            this.applyFilter();
        });
    }

    hasResultFilters() {
        return Boolean(
            this.filterAvailable?.checked ||
            this.filterUnavailable?.checked ||
            this.filterOnline?.checked ||
            this.fromYear?.value.trim() ||
            this.toYear?.value.trim() ||
            (
                this.sort?.value &&
                this.sort.value !== "relevance"
            )
        );
    }

    restoreState() {
        const params = new URLSearchParams(window.location.search);

        if (this.filterAvailable) {
            this.filterAvailable.checked =
                params.get("available") === "true";
        }

        if (this.filterUnavailable) {
            this.filterUnavailable.checked =
                params.get("onlyUnavailable") === "true";
        }

        if (this.filterOnline) {
            this.filterOnline.checked =
                params.get("onlyOnline") === "true";
        }

        if (this.fromYear) {
            this.fromYear.value = params.get("fromYear") || "";
        }

        if (this.toYear) {
            this.toYear.value = params.get("toYear") || "";
        }

        if (this.sort) {
            this.sort.value = params.get("sort") || "relevance";
        }

        if (this.keyword && !this.keyword.value) {
            this.keyword.value = params.get("keyword") || "";
        }

        if (this.searchMode && params.has("mode")) {
            this.searchMode.value = params.get("mode") || "all";
        }

        // Xử lý URL cũ có cả hai trạng thái đối nghịch.
        if (
            this.filterAvailable?.checked &&
            this.filterUnavailable?.checked
        ) {
            this.filterUnavailable.checked = false;
        }
    }

    getFilterValues() {
        const fromYear = this.fromYear?.value.trim() || "";
        const toYear = this.toYear?.value.trim() || "";

        if (fromYear && !this.isValidYear(fromYear)) {
            this.showValidationError(
                this.fromYear,
                "Vui lòng nhập năm bắt đầu hợp lệ (1900–2100)."
            );
            return null;
        }

        if (toYear && !this.isValidYear(toYear)) {
            this.showValidationError(
                this.toYear,
                "Vui lòng nhập năm kết thúc hợp lệ (1900–2100)."
            );
            return null;
        }

        if (
            fromYear &&
            toYear &&
            Number(fromYear) > Number(toYear)
        ) {
            this.showValidationError(
                this.toYear,
                "Năm kết thúc phải lớn hơn hoặc bằng năm bắt đầu."
            );
            return null;
        }

        if (
            this.filterAvailable?.checked &&
            this.filterUnavailable?.checked
        ) {
            window.alert(
                "Không thể chọn đồng thời tài liệu còn bản và hết bản."
            );
            return null;
        }

        return {
            available: this.filterAvailable?.checked === true,
            onlyUnavailable: this.filterUnavailable?.checked === true,
            onlyOnline: this.filterOnline?.checked === true,
            fromYear,
            toYear,
            sort: this.sort?.value.trim() || "relevance"
        };
    }

    isValidYear(value) {
        if (!/^\d{4}$/.test(value)) {
            return false;
        }

        const year = Number(value);

        return Number.isInteger(year) &&
            year >= 1900 &&
            year <= 2100;
    }

    showValidationError(input, message) {
        if (!input) {
            window.alert(message);
            return;
        }

        input.setCustomValidity(message);
        input.reportValidity();

        const clearError = () => {
            input.setCustomValidity("");
            input.removeEventListener("input", clearError);
            input.removeEventListener("change", clearError);
        };

        input.addEventListener("input", clearError);
        input.addEventListener("change", clearError);
        input.focus();
    }

    buildSearchUrl({ resetFilters = false } = {}) {
        const url = new URL(window.location.href);
        const params = url.searchParams;

        const keyword =
            this.keyword?.value.trim() ||
            params.get("keyword") ||
            "";

        const mode =
            this.searchMode?.value ||
            params.get("mode") ||
            "all";

        if (keyword) {
            params.set("keyword", keyword);
        } else {
            params.delete("keyword");
        }

        params.set("mode", mode);

        if (resetFilters) {
            [
                "available",
                "onlyUnavailable",
                "onlyOnline",
                "fromYear",
                "toYear",
                "sort"
            ].forEach(key => params.delete(key));
        } else {
            const filters = this.getFilterValues();

            if (!filters) {
                return null;
            }

            this.setOrDelete(
                params,
                "available",
                filters.available ? "true" : ""
            );

            this.setOrDelete(
                params,
                "onlyUnavailable",
                filters.onlyUnavailable ? "true" : ""
            );

            this.setOrDelete(
                params,
                "onlyOnline",
                filters.onlyOnline ? "true" : ""
            );

            this.setOrDelete(
                params,
                "fromYear",
                filters.fromYear
            );

            this.setOrDelete(
                params,
                "toYear",
                filters.toYear
            );

            this.setOrDelete(
                params,
                "sort",
                filters.sort === "relevance"
                    ? "relevance"
                    : filters.sort
            );
        }

        // Khi áp dụng bộ lọc phải quay về trang đầu.
        params.set("page", "1");

        // Không tự thay đổi pageSize của Controller.
        params.delete("pageSize");

        // Xóa tham số rỗng.
        for (const [key, value] of [...params.entries()]) {
            if (value.trim() === "") {
                params.delete(key);
            }
        }

        url.search = params.toString();

        return url;
    }

    setOrDelete(params, key, value) {
        if (value) {
            params.set(key, value);
        } else {
            params.delete(key);
        }
    }

    applyFilter() {
        if (this.isNavigating) {
            return;
        }

        const url = this.buildSearchUrl();

        if (url) {
            this.navigate(url);
        }
    }

    resetFilter() {
        if (this.isNavigating) {
            return;
        }

        [
            this.filterAvailable,
            this.filterUnavailable,
            this.filterOnline
        ].forEach(element => {
            if (element) {
                element.checked = false;
            }
        });

        if (this.fromYear) {
            this.fromYear.value = "";
            this.fromYear.setCustomValidity("");
        }

        if (this.toYear) {
            this.toYear.value = "";
            this.toYear.setCustomValidity("");
        }

        if (this.sort) {
            this.sort.value = "relevance";
        }

        const url = this.buildSearchUrl({
            resetFilters: true
        });

        if (url) {
            this.navigate(url);
        }
    }

    navigate(url) {
        if (this.isNavigating) {
            return;
        }

        this.isNavigating = true;
        this.setControlsDisabled(true);
        this.showLoading();

        window.location.assign(url.toString());
    }

    setControlsDisabled(disabled) {
        [this.btnApply, this.btnReset].forEach(control => {
            if (!control) {
                return;
            }

            control.disabled = disabled;
            control.setAttribute(
                "aria-disabled",
                String(disabled)
            );
        });
    }

    showLoading() {
        if (this.loadingElement?.isConnected) {
            return;
        }

        const existing = document.querySelector(
            ".book-loading-overlay"
        );

        if (existing) {
            this.loadingElement = existing;
            return;
        }

        const loading = document.createElement("div");

        loading.className = "book-loading-overlay";
        loading.setAttribute("role", "status");
        loading.setAttribute("aria-live", "polite");

        const spinner = document.createElement("div");

        spinner.className = "spinner-border text-primary";
        spinner.setAttribute("aria-hidden", "true");

        const message = document.createElement("div");

        message.className = "mt-3";
        message.textContent = "Đang tải kết quả...";

        loading.append(spinner, message);
        document.body.appendChild(loading);

        this.loadingElement = loading;
    }

    hideLoading() {
        document.querySelector(
            ".book-loading-overlay"
        )?.remove();

        this.loadingElement = null;
        this.isNavigating = false;

        this.setControlsDisabled(false);
    }
}

document.addEventListener("DOMContentLoaded", () => {
    if (window.bookSearchInstance) {
        return;
    }

    window.bookSearchInstance = new BookSearch();
});
