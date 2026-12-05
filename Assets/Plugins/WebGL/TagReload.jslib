mergeInto(LibraryManager.library, {
  // Tag Game auto update on the web: reload the page so the browser fetches the new build
  TagReload: function () { window.location.reload(); }
});
