/*
  Light or dark: the reader's last choice, otherwise what the system prefers.
  Loaded in <head>, not deferred, so the page is painted in the right theme from the first
  frame. The button's words belong to lang.js, which owns every word of the interface.
*/
(function () {
  "use strict";

  var STORAGE_KEY = "plcfw-docs-theme";
  var THEMES = ["light", "dark"];
  var root = document.documentElement;
  var prefersDark = window.matchMedia ? window.matchMedia("(prefers-color-scheme: dark)") : null;

  function isTheme(value) {
    return THEMES.indexOf(value) !== -1;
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

  function store(theme) {
    try {
      localStorage.setItem(STORAGE_KEY, theme);
    } catch (refused) {
      // See stored(): the theme still changes, it is only not remembered.
    }
  }

  function system() {
    return prefersDark && prefersDark.matches ? "dark" : "light";
  }

  function apply(theme) {
    root.setAttribute("data-theme", theme);
    var button = document.querySelector(".theme-toggle");
    if (button) {
      button.setAttribute("aria-pressed", String(theme === "dark"));
    }
  }

  // The reader's choice is also kept here, so it holds for the rest of the visit even where
  // storage refuses to remember it.
  var chosen = isTheme(stored()) ? stored() : null;

  apply(chosen || system());

  // Follow the system only while the reader has not chosen.
  if (prefersDark && prefersDark.addEventListener) {
    prefersDark.addEventListener("change", function () {
      if (!chosen) {
        apply(system());
      }
    });
  }

  document.addEventListener("DOMContentLoaded", function () {
    var button = document.querySelector(".theme-toggle");
    if (!button) {
      return;
    }
    apply(root.getAttribute("data-theme"));
    button.addEventListener("click", function () {
      var next = root.getAttribute("data-theme") === "dark" ? "light" : "dark";
      chosen = next;
      store(next);
      apply(next);
    });
  });
})();
