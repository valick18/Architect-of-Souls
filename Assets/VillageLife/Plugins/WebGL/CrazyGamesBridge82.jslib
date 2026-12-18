mergeInto(LibraryManager.library, {
  VL_CrazyGamesInit82: function (goNamePtr) {
    try {
      var goName = UTF8ToString(goNamePtr);
      if (typeof window === "undefined" || !window.CrazyGames || !window.CrazyGames.SDK) return;
      var sdk = window.CrazyGames.SDK;

      var notifyMute = function () {
        try {
          if (sdk.game && sdk.game.settings && typeof sdk.game.settings.muteAudio !== "undefined") {
            SendMessage(goName, "OnCrazyMuteChanged", sdk.game.settings.muteAudio ? "1" : "0");
          }
        } catch (e) {}
      };

      var attach = function () {
        try {
          notifyMute();
          if (sdk.game && typeof sdk.game.addSettingsChangeListener === "function") {
            sdk.game.addSettingsChangeListener(function (newSettings) {
              try {
                if (newSettings && typeof newSettings.muteAudio !== "undefined") {
                  SendMessage(goName, "OnCrazyMuteChanged", newSettings.muteAudio ? "1" : "0");
                }
              } catch (e) {}
            });
          }
          if (sdk.game && typeof sdk.game.loadingStop === "function") {
            sdk.game.loadingStop();
          }
        } catch (e) {}
      };

      if (typeof sdk.init === "function") {
        var p = sdk.init();
        if (p && typeof p.then === "function") {
          p.then(attach).catch(attach);
        } else {
          attach();
        }
      } else {
        attach();
      }
    } catch (e) {}
  },

  VL_CrazyGamesGameplay82: function (active) {
    try {
      if (typeof window === "undefined" || !window.CrazyGames || !window.CrazyGames.SDK || !window.CrazyGames.SDK.game) return;
      var game = window.CrazyGames.SDK.game;
      if (active && typeof game.gameplayStart === "function") game.gameplayStart();
      else if (!active && typeof game.gameplayStop === "function") game.gameplayStop();
    } catch (e) {}
  }
});
