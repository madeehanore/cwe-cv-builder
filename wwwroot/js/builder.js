(function () {
  function getAntiforgeryToken() {
    var input = document.querySelector('input[name="__RequestVerificationToken"]');
    return input ? input.value : null;
  }

  async function callEnhanceHandler(handlerName, text) {
    var token = getAntiforgeryToken();
    var url = window.location.pathname + "?handler=" + handlerName;

    var response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "RequestVerificationToken": token || ""
      },
      body: JSON.stringify({ text: text })
    });

    var data = await response.json();
    if (!response.ok) {
      throw new Error(data.error || "Something went wrong reaching the AI service.");
    }
    return data.enhancedText;
  }

  // Wires one "Improve my wording" block: a textarea, a button, a result panel,
  // and accept/dismiss actions that either keep the enhanced text or discard it.
  function wireAiBlock(opts) {
    var btn = document.getElementById(opts.btnId);
    if (!btn) return;

    var textarea = document.getElementById(opts.textareaId);
    var resultBox = document.getElementById(opts.resultId);
    var resultText = document.getElementById(opts.resultTextId);
    var hiddenInput = document.getElementById(opts.hiddenInputId);
    var acceptBtn = document.getElementById(opts.acceptBtnId);
    var dismissBtn = document.getElementById(opts.dismissBtnId);

    btn.addEventListener("click", async function () {
      var text = textarea.value.trim();
      if (!text) {
        textarea.focus();
        return;
      }

      var originalLabel = btn.innerHTML;
      btn.disabled = true;
      btn.innerHTML = "<i class=\"ti ti-loader-2 spin\"></i> Thinking…";

      try {
        var enhanced = await callEnhanceHandler(opts.handler, text);
        resultText.textContent = enhanced;
        resultBox.style.display = "block";
      } catch (err) {
        resultText.textContent = err.message;
        resultBox.style.display = "block";
        resultBox.classList.add("ai-result-error");
      } finally {
        btn.disabled = false;
        btn.innerHTML = originalLabel;
      }
    });

    if (acceptBtn) {
      acceptBtn.addEventListener("click", function () {
        hiddenInput.value = resultText.textContent;
        resultBox.style.display = "none";
        resultBox.classList.remove("ai-result-error");
        if (opts.onAccept) opts.onAccept(resultText.textContent);
      });
    }

    if (dismissBtn) {
      dismissBtn.addEventListener("click", function () {
        hiddenInput.value = "";
        resultBox.style.display = "none";
        resultBox.classList.remove("ai-result-error");
      });
    }
  }

  function wireLivePreview() {
    var nameInput = document.querySelector('[name="Input.FullName"]');
    var phoneInput = document.querySelector('[name="Input.PhoneNumber"]');
    var emailInput = document.querySelector('[name="Input.EmailAddress"]');
    var locationInput = document.querySelector('[name="Input.Location"]');
    var summaryInput = document.getElementById("summaryOriginal");

    var previewName = document.getElementById("previewName");
    var previewMeta = document.getElementById("previewMeta");
    var previewSummary = document.getElementById("previewSummary");

    if (!previewName) return;

    function update() {
      previewName.textContent = (nameInput && nameInput.value.trim()) || "Your name";
      var metaParts = [phoneInput && phoneInput.value, emailInput && emailInput.value, locationInput && locationInput.value]
        .filter(function (v) { return v && v.trim(); });
      previewMeta.textContent = metaParts.length ? metaParts.join(" · ") : "Phone · Email · Location";
      previewSummary.textContent = (summaryInput && summaryInput.value.trim()) || "Your professional summary will appear here as you type.";
    }

    [nameInput, phoneInput, emailInput, locationInput, summaryInput].forEach(function (el) {
      if (el) el.addEventListener("input", update);
    });
    update();
  }

  function wirePhotoUpload() {
    var fileInput = document.getElementById("photoFile");
    if (!fileInput) return;

    var previewImg = document.getElementById("photoPreviewImg");
    var previewIcon = document.getElementById("photoPreviewIcon");
    var largePreviewWrap = document.getElementById("previewPhotoWrap");
    var largePreviewImg = document.getElementById("previewPhoto");

    fileInput.addEventListener("change", function () {
      var file = fileInput.files && fileInput.files[0];
      if (!file) return;

      var reader = new FileReader();
      reader.onload = function (e) {
        previewImg.src = e.target.result;
        previewImg.style.display = "block";
        if (previewIcon) previewIcon.style.display = "none";

        if (largePreviewImg && largePreviewWrap) {
          largePreviewImg.src = e.target.result;
          largePreviewWrap.style.display = "block";
        }
      };
      reader.readAsDataURL(file);
    });
  }

  document.addEventListener("DOMContentLoaded", function () {
    wireLivePreview();
    wirePhotoUpload();

    wireAiBlock({
      btnId: "enhanceSummaryBtn",
      textareaId: "summaryOriginal",
      resultId: "summaryAiResult",
      resultTextId: "summaryAiText",
      hiddenInputId: "summaryAiEnhancedInput",
      acceptBtnId: "acceptSummaryBtn",
      dismissBtnId: "dismissSummaryBtn",
      handler: "EnhanceSummary",
      onAccept: function (text) {
        var previewSummary = document.getElementById("previewSummary");
        if (previewSummary) previewSummary.textContent = text;
      }
    });

    wireAiBlock({
      btnId: "enhanceWorkBtn",
      textareaId: "workDescOriginal",
      resultId: "workAiResult",
      resultTextId: "workAiText",
      hiddenInputId: "workAiEnhancedInput",
      acceptBtnId: "acceptWorkBtn",
      dismissBtnId: "dismissWorkBtn",
      handler: "EnhanceDescription"
    });

    wireAiBlock({
      btnId: "enhanceVolBtn",
      textareaId: "volDescOriginal",
      resultId: "volAiResult",
      resultTextId: "volAiText",
      hiddenInputId: "volAiEnhancedInput",
      acceptBtnId: "acceptVolBtn",
      dismissBtnId: "dismissVolBtn",
      handler: "EnhanceDescription"
    });

    wireAiBlock({
      btnId: "enhanceExtraBtn",
      textareaId: "extraDescOriginal",
      resultId: "extraAiResult",
      resultTextId: "extraAiText",
      hiddenInputId: "extraAiEnhancedInput",
      acceptBtnId: "acceptExtraBtn",
      dismissBtnId: "dismissExtraBtn",
      handler: "EnhanceDescription"
    });

    wireAiBlock({
      btnId: "enhanceProjBtn",
      textareaId: "projDescOriginal",
      resultId: "projAiResult",
      resultTextId: "projAiText",
      hiddenInputId: "projAiEnhancedInput",
      acceptBtnId: "acceptProjBtn",
      dismissBtnId: "dismissProjBtn",
      handler: "EnhanceDescription"
    });
  });

  // Starter-phrase chips: tap to drop an editable example line into the target
  // textarea. Appends if there's already text, so ideas can be stacked.
  document.addEventListener("DOMContentLoaded", function () {
    document.querySelectorAll(".starter-chip").forEach(function (chip) {
      chip.addEventListener("click", function () {
        var target = document.getElementById(chip.getAttribute("data-target"));
        if (!target) return;
        var text = chip.textContent.trim();
        target.value = target.value.trim() ? target.value.trim() + " " + text : text;
        target.focus();
        target.dispatchEvent(new Event("input"));
      });
    });
  });
})();
