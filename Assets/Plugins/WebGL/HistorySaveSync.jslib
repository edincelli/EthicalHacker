mergeInto(LibraryManager.library, {
  SynchronizeSaveFiles: function () {
    // Serialize requests so a write during an in-flight sync gets another flush.
    if (Module.historySaveSyncRunning) {
      Module.historySaveSyncPending = true;
      return;
    }
    var flush = function () {
      Module.historySaveSyncRunning = true;
      Module.historySaveSyncPending = false;
      FS.syncfs(false, function (error) {
        Module.historySaveSyncRunning = false;
        if (error) SendMessage('SaveFileSync', 'OnSyncFailed', String(error));
        if (Module.historySaveSyncPending) flush();
      });
    };
    flush();
  }
});
