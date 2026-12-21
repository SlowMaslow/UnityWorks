mergeInto(LibraryManager.library, {
  ClimbMobile: function() {
    return window.matchMedia('(pointer: coarse)').matches || /iPhone|iPad|Android/i.test(navigator.userAgent) ? 1 : 0;
  },
  ClimbInsets: function(out) {
    var insets = window.climbInsets;
    if (insets) HEAPF32.set(insets, out >> 2);
  }
});
