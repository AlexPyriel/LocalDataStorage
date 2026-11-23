mergeInto(LibraryManager.library, {
  // false: from memory to IndexedDB.
  GdfLocalDataStorage_SyncFs: function () {
    FS.syncfs(false, function (err) {
      if (err) console.error("[LocalDataStorage] IndexedDB flush failed", err);
    });
  },
});
