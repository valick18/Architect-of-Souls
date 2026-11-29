mergeInto(LibraryManager.library, {
  VL_WebGLSyncFS75: function () {
    try {
      if (typeof FS !== "undefined" && typeof FS.syncfs === "function") {
        FS.syncfs(false, function (err) {
          if (err && typeof console !== "undefined" && console.warn) {
            console.warn("[VillageLife] IDBFS syncfs warning:", err);
          }
        });
      }
    } catch (e) {}
  },

  VL_WebGLMirrorSet75: function (keyPtr, valPtr) {
    try {
      if (typeof window === "undefined" || !window.localStorage) return;
      var key = "AOS_SAVE75_" + UTF8ToString(keyPtr);
      var val = UTF8ToString(valPtr);
      window.localStorage.setItem(key, val);
    } catch (e) {
      // QuotaExceededError or private mode: ignore silently, IDBFS remains primary
    }
  },

  VL_WebGLMirrorHas75: function (keyPtr) {
    try {
      if (typeof window === "undefined" || !window.localStorage) return 0;
      var key = "AOS_SAVE75_" + UTF8ToString(keyPtr);
      var v = window.localStorage.getItem(key);
      return v && v.length > 0 ? 1 : 0;
    } catch (e) {
      return 0;
    }
  },

  VL_WebGLMirrorGet75: function (keyPtr) {
    try {
      if (typeof window === "undefined" || !window.localStorage) return 0;
      var key = "AOS_SAVE75_" + UTF8ToString(keyPtr);
      var v = window.localStorage.getItem(key);
      if (!v) return 0;
      var len = lengthBytesUTF8(v) + 1;
      var buf = _malloc(len);
      stringToUTF8(v, buf, len);
      return buf;
    } catch (e) {
      return 0;
    }
  },

  VL_WebGLMirrorDelete75: function (keyPtr) {
    try {
      if (typeof window === "undefined" || !window.localStorage) return;
      var key = "AOS_SAVE75_" + UTF8ToString(keyPtr);
      window.localStorage.removeItem(key);
    } catch (e) {}
  }
});
