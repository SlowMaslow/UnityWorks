(() => {
  const get = id => document.getElementById(id);
  const canvas = get("game");
  const cover = get("cover");
  const expand = get("expand");
  const ru = /^ru/i.test(navigator.language);
  const text = (en, russian) => ru ? russian : en;
  document.documentElement.lang = ru ? "ru" : "en";
  const about = get("about");
  about.title = text("Credits", "Об игре");
  about.setAttribute("aria-label", about.title);
  about.onclick = () => get("credits").showModal();
  get("turn").textContent = text("Rotate your device to play", "Поверните устройство горизонтально");
  get("progress").setAttribute("aria-label", text("Loading", "Загрузка"));
  get("retry").textContent = text("Retry", "Повторить");
  get("retry").onclick = () => location.reload();
  const fullscreen = text("Fullscreen", "На весь экран");
  expand.title = fullscreen;
  expand.setAttribute("aria-label", fullscreen);
  let player;
  expand.disabled = true;
  expand.hidden = !document.fullscreenEnabled && !document.webkitFullscreenEnabled;
  expand.onclick = () => {
    canvas.focus();
    player.SetFullscreen(1);
  };

  function fail(error) {
    console.error(error);
    document.body.classList.add("failed");
    cover.classList.remove("ready");
    get("meter").hidden = true;
    get("failure").hidden = false;
    get("message").textContent = text("Couldn’t load the game.", "Не удалось загрузить игру.");
    expand.disabled = true;
  }
  function show(value) {
    const bar = get("progress");
    if (value <= bar.value) return;
    bar.value = value;
    get("percent").textContent = value + "%";
  }

  config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, 2);
  config.showBanner = (message, type) => type === "error" ? fail(message) : console.warn(message);
  const loader = document.createElement("script");
  loader.src = loaderUrl;
  loader.onerror = () => fail("Unity loader unavailable");
  loader.onload = async () => {
    try {
      player = await createUnityInstance(canvas, config, fraction => show(Math.floor(fraction * 99)));
      if (document.body.classList.contains("failed")) return;
      show(100);
      expand.disabled = false;
      setTimeout(() => {
        if (document.body.classList.contains("failed")) return;
        cover.classList.add("ready");
        canvas.focus({preventScroll:true});
      }, 240);
    } catch (error) {
      fail(error);
    }
  };
  document.body.appendChild(loader);
})();
