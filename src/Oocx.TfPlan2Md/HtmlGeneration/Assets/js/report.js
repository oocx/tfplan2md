// tfplan2md HTML report script: search, copy to clipboard, keyboard navigation, expand or collapse all, and opening
// the card a link points to (171 architecture §3.4, §3.5.1).
//
// The report is complete without this script (R5): the server renders every fact, and CSS does the filters, toggles,
// popovers and dialogs. The script only adds what CSS cannot do, and it may be blocked at any time, so nothing else
// depends on it. Rules: build elements with createElement and set text with textContent only; keep no state outside
// the page (no storage, cookies or origin checks: the PR Artifacts preview runs in a null-origin sandbox); make no
// network request (the CSP blocks them anyway). The build embeds this file with its CSP hash and drops lines that
// hold only a comment, so use line comments only.
(function () {
  "use strict";

  var articles = Array.prototype.slice.call(document.querySelectorAll(".changes article.resource"));
  if (articles.length === 0) {
    return;
  }

  // Expand all / Collapse all: without the script the stylesheet forces what each card shows, which its own toggle
  // cannot change. With it, the choice sets or clears open on every card, so each card can still be toggled
  // afterwards; "As rendered" restores the state each card was written with. data-script turns the stylesheet's
  // override off. A click on the checked option applies it again; a change without a click (assistive technology)
  // applies it too.
  var cards = articles
    .map(function (article) { return article.querySelector(":scope > details"); })
    .filter(function (details) { return details !== null; });
  var rendered = cards.map(function (details) { return details.open; });
  document.documentElement.setAttribute("data-script", "");
  [["xs-default", null], ["xs-open", true], ["xs-closed", false]].forEach(function (option) {
    var radio = document.getElementById(option[0]);
    if (!radio) {
      return;
    }
    var apply = function () {
      cards.forEach(function (details, index) {
        details.open = option[1] === null ? rendered[index] : option[1];
      });
    };
    radio.addEventListener("click", apply);
    radio.addEventListener("change", apply);
  });

  // A link to a resource opens its card and the cards around it: on a click (also a repeated one, which
  // changes no hash), and when the page opens with, or goes to, a resource's address. Without the script the
  // stylesheet opens the target.
  function openCard(hash) {
    var target = hash.length > 1 ? document.getElementById(hash.slice(1)) : null;
    if (!target || !target.matches("article.resource")) {
      return;
    }
    var details = target.querySelector(":scope > details");
    while (details) {
      details.open = true;
      details = details.parentElement.closest("details");
    }
    // A link outside the navigator, such as a failed check, can lead to a resource that a filter or the search hides.
    var summary = target.querySelector(":scope > details > summary");
    if (summary && !summary.checkVisibility()) {
      showAll();
      target.scrollIntoView({ block: "start" });
    }
  }

  // The navigator and the tally list the resources in the same order as the cards (depth first, merged children
  // after their parent). Each search result is applied to all of them, so the live count and the navigator follow.
  var mirrors = [".navigator li[data-action]", ".tally li[data-action]"]
    .map(function (selector) { return Array.prototype.slice.call(document.querySelectorAll(selector)); })
    .filter(function (list) { return list.length === articles.length; });

  // The change map sorts its squares by risk, so each one is found by the card it links to.
  var squares = {};
  document.querySelectorAll(".change-map a").forEach(function (square) { squares[square.hash.slice(1)] = square; });
  if (articles.every(function (article) { return squares[article.id]; })) {
    mirrors.push(articles.map(function (article) { return squares[article.id]; }));
  }

  // Search over each card's address and summary line, and the names of the networks and addresses in the card.
  var search = document.getElementById("search");
  var haystacks = articles.map(function (article) {
    var summary = article.querySelector(":scope > details > summary");
    var names = Array.prototype.filter.call(article.querySelectorAll(".net-name"), function (name) { return name.closest(".resource") === article; })
      .map(function (name) { return name.textContent; });
    return ((article.getAttribute("data-address") || "") + " " + (summary ? summary.textContent : "") + " " + names.join(" ")).toLowerCase();
  });

  function applySearch() {
    var query = search.value.trim().toLowerCase();
    var hits = haystacks.map(function (text) { return query === "" || text.indexOf(query) >= 0; });
    // A missed parent keeps its matching merged children: the stylesheet shows them as cards of their own.
    [articles].concat(mirrors).forEach(function (list) {
      list.forEach(function (element, index) {
        if (hits[index]) {
          element.removeAttribute("data-search");
        } else {
          element.setAttribute("data-search", "miss");
        }
      });
    });
  }

  // Removes every filter and the search.
  function showAll() {
    var form = document.querySelector("#filters form");
    if (form) {
      form.reset();
    }
    if (search) {
      search.value = "";
      applySearch();
    }
  }

  document.addEventListener("click", function (event) {
    var link = event.target.closest("a[href^='#']");
    if (link && !event.ctrlKey && !event.metaKey && !event.shiftKey) {
      openCard(link.hash);
    }
  });
  window.addEventListener("hashchange", function () { openCard(window.location.hash); });
  openCard(window.location.hash);

  if (search) {
    search.parentElement.hidden = false;
    search.addEventListener("input", applySearch);
    search.addEventListener("keydown", function (event) {
      if (event.key === "Escape" && search.value !== "") {
        search.value = "";
        applySearch();
        event.preventDefault();
      }
    });
  }

  var help = document.getElementById("keys");
  if (help) {
    help.hidden = false;
  }

  // Copy: a button after every value marked data-copy (full IDs and other long values). Without the script, one click selects
  // the whole value (user-select: all). The Clipboard API may be refused in a sandboxed frame; then the value is
  // selected and copied with the copy command, and if that fails too, the button asks for Ctrl+C.
  function selectText(element) {
    var range = document.createRange();
    range.selectNodeContents(element);
    var selection = window.getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
  }

  function copyBySelection(element) {
    selectText(element);
    try {
      return document.execCommand("copy");
    } catch (error) {
      return false;
    }
  }

  function showResult(button, text) {
    button.textContent = text;
    window.setTimeout(function () { button.textContent = "📋"; }, 1500);
  }

  function copy(button, element) {
    var text = element.textContent;
    var fallback = function () {
      showResult(button, copyBySelection(element) ? "✓" : "Ctrl+C");
    };
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(function () { showResult(button, "✓"); }, fallback);
        return;
      }
    } catch (error) {
      // The API exists but refuses synchronously: use the selection instead.
    }
    fallback();
  }

  Array.prototype.forEach.call(document.querySelectorAll("code[data-copy]"), function (element) {
    var button = document.createElement("button");
    button.type = "button";
    button.textContent = "📋";
    button.setAttribute("aria-label", "Copy " + element.textContent);
    button.setAttribute("data-copy-button", "");
    button.addEventListener("click", function () { copy(button, element); });
    element.after(button);
  });

  // Keyboard: j / k move to the next or previous visible resource, e opens or closes it, / goes to the search field.
  function visibleArticles() {
    return articles.filter(function (article) { return article.checkVisibility(); });
  }

  function currentArticle() {
    var focused = document.activeElement;
    var article = focused && focused.closest ? focused.closest("article.resource") : null;
    if (article) {
      return article;
    }
    var hash = window.location.hash.slice(1);
    var target = hash ? document.getElementById(hash) : null;
    return target && target.matches("article.resource") ? target : null;
  }

  function move(step) {
    var list = visibleArticles();
    if (list.length === 0) {
      return;
    }
    var index = list.indexOf(currentArticle());
    var next = index < 0 ? (step > 0 ? 0 : list.length - 1) : Math.min(Math.max(index + step, 0), list.length - 1);
    var summary = list[next].querySelector(":scope > details > summary");
    if (summary) {
      summary.focus({ preventScroll: true });
    }
    list[next].scrollIntoView({ block: "start" });
  }

  function isTyping(target) {
    return target && (target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName));
  }

  document.addEventListener("keydown", function (event) {
    if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey || isTyping(event.target)) {
      return;
    }
    if (document.querySelector("dialog:modal")) {
      return;
    }
    if (event.key === "j" || event.key === "k") {
      move(event.key === "j" ? 1 : -1);
      event.preventDefault();
    } else if (event.key === "e") {
      var article = currentArticle();
      var details = article ? article.querySelector(":scope > details") : null;
      if (details) {
        details.open = !details.open;
        event.preventDefault();
      }
    } else if (event.key === "/" && search) {
      search.focus();
      event.preventDefault();
    }
  });
})();
