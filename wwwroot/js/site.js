// ניהול ממשק הצ'אט של עוזר הקניות AI בצד הלקוח ושליחת בקשות JSON מוגנות לשרת MVC
(function () {
    const toggleBtn = document.getElementById("ocAiToggle");
    const closeBtn = document.getElementById("ocAiClose");
    const panel = document.getElementById("ocAiPanel");
    const form = document.getElementById("ocAiForm");
    const input = document.getElementById("ocAiInput");
    const sendBtn = document.getElementById("ocAiSend");
    const messagesEl = document.getElementById("ocAiMessages");

    if (!toggleBtn || !panel || !form || !input || !sendBtn || !messagesEl) {
        return;
    }

    function setOpen(open) {
        panel.hidden = !open;
        toggleBtn.setAttribute("aria-expanded", open ? "true" : "false");
        if (open) {
            input.focus();
        }
    }

    toggleBtn.addEventListener("click", function () {
        setOpen(panel.hidden);
    });

    if (closeBtn) {
        closeBtn.addEventListener("click", function () {
            setOpen(false);
        });
    }

    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape" && !panel.hidden) {
            setOpen(false);
        }
    });

    document.querySelectorAll("[data-ai-prompt]").forEach(function (chip) {
        chip.addEventListener("click", function () {
            const promptText = chip.getAttribute("data-ai-prompt") || "";
            if (!promptText) {
                return;
            }
            input.value = promptText;
            form.requestSubmit();
        });
    });

    function appendMessage(text, kind) {
        const msg = document.createElement("div");
        msg.className = "oc-ai-msg " + kind;
        msg.textContent = text;
        messagesEl.appendChild(msg);
        messagesEl.scrollTop = messagesEl.scrollHeight;
        return msg;
    }

    function appendTypingIndicator() {
        const msg = document.createElement("div");
        msg.className = "oc-ai-msg oc-ai-msg-bot is-loading";
        msg.setAttribute("aria-label", "מקלידה...");

        const dots = document.createElement("span");
        dots.className = "oc-ai-typing";
        dots.setAttribute("aria-hidden", "true");
        for (let i = 0; i < 3; i++) {
            dots.appendChild(document.createElement("span"));
        }

        msg.appendChild(dots);
        messagesEl.appendChild(msg);
        messagesEl.scrollTop = messagesEl.scrollHeight;
        return msg;
    }

    function appendRecommendedProducts(products) {
        if (!Array.isArray(products) || products.length === 0) {
            return;
        }

        const list = document.createElement("div");
        list.className = "oc-ai-products";

        products.forEach(function (p) {
            const card = document.createElement("a");
            card.className = "oc-ai-product";
            card.href = "/Products/Details/" + encodeURIComponent(p.id);

            if (p.image) {
                const img = document.createElement("img");
                img.src = p.image;
                img.alt = p.name || "";
                card.appendChild(img);
            }

            const body = document.createElement("div");
            body.className = "oc-ai-product-body";

            const title = document.createElement("strong");
            title.textContent = p.name || "";
            body.appendChild(title);

            const meta = document.createElement("span");
            const priceVal = typeof p.effectivePrice === "number" ? p.effectivePrice.toFixed(2) : p.effectivePrice;
            meta.textContent = (p.categoryName ? p.categoryName + " · " : "") + priceVal + " ₪ · במלאי: " + p.stockQuantity;
            body.appendChild(meta);

            card.appendChild(body);
            list.appendChild(card);
        });

        messagesEl.appendChild(list);
        messagesEl.scrollTop = messagesEl.scrollHeight;
    }

    form.addEventListener("submit", async function (e) {
        e.preventDefault();
        const question = input.value.trim();
        if (question.length < 2) {
            appendMessage("יש להזין שאלה באורך של לפחות 2 תווים.", "oc-ai-msg-error");
            return;
        }

        appendMessage(question, "oc-ai-msg-user");
        input.value = "";
        sendBtn.disabled = true;

        const loadingEl = appendTypingIndicator();

        try {
            const tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
            const headers = { "Content-Type": "application/json" };
            if (tokenInput && tokenInput.value) {
                headers["RequestVerificationToken"] = tokenInput.value;
            }

            const response = await fetch(form.getAttribute("action") || "/AiAssistant/Ask", {
                method: "POST",
                headers: headers,
                body: JSON.stringify({ question: question })
            });

            let data = null;
            try {
                data = await response.json();
            } catch (_) {
                data = null;
            }

            loadingEl.remove();

            if (!response.ok || !data || !data.success) {
                const errText = (data && data.errorMessage)
                    ? data.errorMessage
                    : "שירות ה-AI אינו זמין כרגע. ניתן להמשיך לגלוש ולרכוש בחנות כרגיל.";
                appendMessage(errText, "oc-ai-msg-error");
                return;
            }

            appendMessage(data.answer || "לא נמצאה תשובה.", "oc-ai-msg-bot");
            appendRecommendedProducts(data.recommendedProducts);
        } catch (_) {
            loadingEl.remove();
            appendMessage("לא ניתן היה להתחבר לשרת ה-AI כרגע. החנות ממשיכה לפעול כרגיל.", "oc-ai-msg-error");
        } finally {
            sendBtn.disabled = false;
            input.focus();
        }
    });
})();
