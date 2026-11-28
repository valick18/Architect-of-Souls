mergeInto(LibraryManager.library, {
  VL_PostAnalytics74: function (urlPtr, jsonPtr) {
    try {
      var url = UTF8ToString(urlPtr);
      var json = UTF8ToString(jsonPtr);
      if (typeof fetch === "function") {
        fetch(url, {
          method: "POST",
          mode: "no-cors",
          headers: { "Content-Type": "text/plain;charset=utf-8" },
          body: json,
          keepalive: true
        }).catch(function () {});
      } else if (typeof navigator !== "undefined" && navigator.sendBeacon) {
        navigator.sendBeacon(url, json);
      }
    } catch (e) {}
  }
});
