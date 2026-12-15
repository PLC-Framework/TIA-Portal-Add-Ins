/*
  Which language the page is read in, and the table of contents of that language.

  The page holds both languages, each in an <article lang="..">, and shows one. The choice is,
  in order: ?lang= in the address, the reader's last choice, the browser's languages, and
  English, the language that leads. Loaded in <head>, not deferred, so the language is set
  before the first paint; everything that needs the page waits for DOMContentLoaded.

  Anchors carry the language - en-getting-started, es-getting-started - and a link that names
  a chapter without it (#getting-started, which is how both READMEs link here) lands on that
  chapter in the language on screen.

  Every word of the interface lives in TEXT, the theme button's included.
*/
(function () {
  "use strict";

  var LANGUAGES = ["en", "es"];
  var DEFAULT_LANGUAGE = "en";
  var STORAGE_KEY = "plcfw-docs-lang";
  var PREFIX = new RegExp("^(" + LANGUAGES.join("|") + ")-");
  var TEXT = {
    en: {
      contents: "Contents",
      menu: "Show or hide the contents",
      theme: "Switch between light and dark"
    },
    es: {
      contents: "Contenido",
      menu: "Mostrar u ocultar el contenido",
      theme: "Cambiar entre claro y oscuro"
    }
  };
  var root = document.documentElement;

  function isLanguage(value) {
    return LANGUAGES.indexOf(value) !== -1;
  }

  // Storage can be refused - a page opened from disk in some browsers, a private window. That
  // costs remembering the choice and nothing else, so the refusal is answered as "no choice".
  function stored() {
    try {
      return localStorage.getItem(STORAGE_KEY);
    } catch (refused) {
      return null;
    }
  }

  function store(lang) {
    try {
      localStorage.setItem(STORAGE_KEY, lang);
    } catch (refused) {
      // See stored(): the language still changes, it is only not remembered.
    }
  }

  function fromAddress() {
    var value = new URLSearchParams(window.location.search).get("lang");
    return isLanguage(value) ? value : null;
  }

  function fromBrowser() {
    var list = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language || ""];
    for (var i = 0; i < list.length; i++) {
      var code = String(list[i]).toLowerCase().split("-")[0];
      if (isLanguage(code)) {
        return code;
      }
    }
    return null;
  }

  function initial() {
    var remembered = stored();
    return fromAddress() || (isLanguage(remembered) ? remembered : null) || fromBrowser() || DEFAULT_LANGUAGE;
  }

  function current() {
    return root.getAttribute("data-lang");
  }

  function articleOf(lang) {
    return document.querySelector('main > article[lang="' + lang + '"]');
  }

  // ---------------------------------------------------------------- table of contents

  function entry(heading, number) {
    var item = document.createElement("li");
    var link = document.createElement("a");
    link.href = "#" + heading.id;
    if (number) {
      var num = document.createElement("span");
      num.className = "num";
      num.textContent = number;
      link.appendChild(num);
    }
    link.appendChild(document.createTextNode(heading.textContent));
    item.appendChild(link);
    return item;
  }

  // Numbers by the rule styles.css numbers the headings with: every section.chapter counts,
  // and every h3 inside it, whether or not it has an id to link to - a heading without one
  // is left out of the contents, never out of the count.
  function buildToc(lang) {
    var toc = document.getElementById("toc");
    var article = articleOf(lang);
    if (!toc || !article) {
      return;
    }
    toc.textContent = "";
    toc.setAttribute("aria-label", TEXT[lang].contents);

    var title = document.createElement("p");
    title.className = "toc-title";
    title.textContent = TEXT[lang].contents;
    toc.appendChild(title);

    var list = document.createElement("ol");
    var chapter = 0;
    Array.prototype.forEach.call(article.children, function (section) {
      if (section.tagName !== "SECTION") {
        return;
      }
      var isChapter = section.classList.contains("chapter");
      if (isChapter) {
        chapter += 1;
      }
      var heading = section.querySelector("h2");
      if (!heading || !heading.id) {
        return;
      }
      if (!isChapter) {
        list.appendChild(entry(heading, ""));
        return;
      }
      var item = entry(heading, chapter + ".");
      var inner = document.createElement("ol");
      Array.prototype.forEach.call(section.querySelectorAll("h3"), function (sub, index) {
        if (sub.id) {
          inner.appendChild(entry(sub, chapter + "." + (index + 1)));
        }
      });
      if (inner.children.length) {
        item.appendChild(inner);
      }
      list.appendChild(item);
    });
    toc.appendChild(list);
  }

  // ---------------------------------------------------------------- anchors

  // The same place in the language on screen: #getting-started and #es-getting-started both
  // become #en-getting-started when English is shown. An anchor with no counterpart is left
  // alone, so a mistyped link fails the way it always would.
  function resolveHash(lang) {
    var id;
    try {
      id = decodeURIComponent(window.location.hash.slice(1));
    } catch (malformed) {
      // A fragment that is not valid percent-encoding (#%) names no heading: it is left alone
      // rather than allowed to stop the page from setting itself up.
      return;
    }
    if (!id) {
      return;
    }
    var wanted = lang + "-" + id.replace(PREFIX, "");
    var target = document.getElementById(wanted);
    if (!target) {
      return;
    }
    if (wanted !== id) {
      history.replaceState(null, "", "#" + wanted);
    }
    target.scrollIntoView();
  }

  // ---------------------------------------------------------------- applying a language

  function setRootLanguage(lang) {
    root.setAttribute("data-lang", lang);
    root.setAttribute("lang", lang);
  }

  function apply(lang) {
    setRootLanguage(lang);

    Array.prototype.forEach.call(document.querySelectorAll("[data-set-lang]"), function (button) {
      button.setAttribute("aria-pressed", String(button.getAttribute("data-set-lang") === lang));
    });

    var menu = document.querySelector(".toc-toggle");
    if (menu) {
      menu.setAttribute("aria-label", TEXT[lang].menu);
      menu.setAttribute("title", TEXT[lang].menu);
    }
    var theme = document.querySelector(".theme-toggle");
    if (theme) {
      theme.setAttribute("aria-label", TEXT[lang].theme);
      theme.setAttribute("title", TEXT[lang].theme);
    }

    var article = articleOf(lang);
    var title = article ? article.querySelector("h1") : null;
    if (title) {
      document.title = title.textContent;
    }

    buildToc(lang);
    resolveHash(lang);
  }

  // A choice made on the page wins from then on, so ?lang= is taken out of the address:
  // reloading must not undo what the reader just chose.
  function choose(lang) {
    store(lang);
    var address = new URL(window.location.href);
    if (address.searchParams.has("lang")) {
      address.searchParams.delete("lang");
      history.replaceState(null, "", address.pathname + address.search + address.hash);
    }
    apply(lang);
  }

  setRootLanguage(initial());

  document.addEventListener("DOMContentLoaded", function () {
    apply(current());

    Array.prototype.forEach.call(document.querySelectorAll("[data-set-lang]"), function (button) {
      button.addEventListener("click", function () {
        choose(button.getAttribute("data-set-lang"));
      });
    });

    var menu = document.querySelector(".toc-toggle");
    if (menu) {
      menu.addEventListener("click", function () {
        var open = document.body.classList.toggle("toc-open");
        menu.setAttribute("aria-expanded", String(open));
      });
    }

    // On a narrow screen the contents cover the page; following a link closes them.
    var toc = document.getElementById("toc");
    if (toc) {
      toc.addEventListener("click", function (event) {
        if (event.target.closest("a") && menu) {
          document.body.classList.remove("toc-open");
          menu.setAttribute("aria-expanded", "false");
        }
      });
    }

    window.addEventListener("hashchange", function () {
      resolveHash(current());
    });
  });
})();
