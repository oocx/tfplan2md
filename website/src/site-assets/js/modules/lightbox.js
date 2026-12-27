function getThemeAwareImageSource(element) {
  const theme = document.documentElement.dataset.theme || "light";
  const src1x = theme === "dark"
    ? (element.dataset.lightboxDark1x || element.dataset.dark1x)
    : (element.dataset.lightboxLight1x || element.dataset.light1x);
  const src2x = theme === "dark"
    ? (element.dataset.lightboxDark2x || element.dataset.dark2x)
    : (element.dataset.lightboxLight2x || element.dataset.light2x);
  return { src1x, src2x };
}

function getPreviewAlt(element) {
  if (element.tagName === "IMG") {
    return element.alt || "Expanded website screenshot";
  }

  const image = element.querySelector("img");
  return image?.alt || "Expanded website screenshot";
}

function applyLightboxWidth(modalImage, element) {
  const rawWidth = element.dataset.lightboxWidth;
  const parsedWidth = rawWidth ? Number.parseInt(rawWidth, 10) : Number.NaN;

  if (Number.isFinite(parsedWidth) && parsedWidth > 0) {
    modalImage.style.width = `${parsedWidth}px`;
    modalImage.classList.add("lightbox-fitted");
  } else {
    modalImage.style.width = "";
    modalImage.classList.remove("lightbox-fitted");
  }
}

export function initLightbox() {
  const modal = document.getElementById("lightbox");
  const modalImage = document.getElementById("lightbox-img");
  const closeButton = modal?.querySelector(".lightbox-close");
  let activeTrigger = null;

  if (!modal || !modalImage || !closeButton) {
    return;
  }

  function closeModal() {
    if (modal.hidden) {
      return;
    }

    const triggerToFocus = activeTrigger;
    activeTrigger = null;
    modal.hidden = true;
    modal.classList.remove("active");
    modalImage.style.width = "";
    modalImage.classList.remove("lightbox-fitted");
    document.body.style.overflow = "";

    if (triggerToFocus && triggerToFocus.tagName === "BUTTON") {
      triggerToFocus.focus();
    }
  }

  function openModal(sourceElement) {
    const { src1x, src2x } = getThemeAwareImageSource(sourceElement);
    if (!src1x) {
      return;
    }

    activeTrigger = sourceElement;
    modalImage.src = src1x;
    modalImage.srcset = src2x ? `${src1x} 1x, ${src2x} 2x` : "";
    modalImage.alt = getPreviewAlt(sourceElement);
    applyLightboxWidth(modalImage, sourceElement);
    modal.hidden = false;
    modal.classList.add("active");
    document.body.style.overflow = "hidden";
    closeButton.focus();
  }

  document.querySelectorAll(".screenshot-clickable, img[data-lightbox-light1x], img[data-light1x]").forEach((element) => {
    element.removeAttribute("onclick");
    element.addEventListener("click", () => openModal(element));
  });

  closeButton.addEventListener("click", closeModal);
  modal.addEventListener("click", (event) => {
    if (event.target === modal) {
      closeModal();
    }
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
      closeModal();
    }
  });
  document.addEventListener("tfplan2md:themechange", () => {
    if (modal.hidden || !activeTrigger) {
      return;
    }

    const { src1x, src2x } = getThemeAwareImageSource(activeTrigger);
    modalImage.src = src1x;
    modalImage.srcset = src2x ? `${src1x} 1x, ${src2x} 2x` : "";
  });
}