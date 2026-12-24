window.faturaLens = {
  language() {
    let saved = null;
    try { saved = localStorage.getItem("language"); } catch { /* storage can be blocked */ }
    const language = saved ?? (navigator.language.toLowerCase().startsWith("tr") ? "tr" : "en");
    document.documentElement.lang = language;
    return language;
  },
  setLanguage(language) {
    document.documentElement.lang = language;
    try { localStorage.setItem("language", language); } catch { /* storage can be blocked */ }
  },
  download(name, text) {
    const url = URL.createObjectURL(new Blob([text], { type: "text/csv;charset=utf-8" }));
    const link = Object.assign(document.createElement("a"), { href: url, download: name });
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
};
