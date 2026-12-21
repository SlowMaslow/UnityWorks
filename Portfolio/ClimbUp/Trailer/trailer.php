<style>
.game-meta.climb-meta {
    --section-py: 0px;
    gap: clamp(24px, 3vw, 36px);
    padding-block: clamp(20px, 2.5vw, 32px);
}
.game-meta > :is(#climb-trailer, #climb-gallery, #cu-tech) {
    width: 100%;
    padding-block: 0;
    margin-block: 0;
}
</style>
<section id="climb-trailer" aria-labelledby="trailer-title" style="max-width:960px;margin-inline:auto">
<h2 id="trailer-title" style="font:600 clamp(20px,2vw,26px) var(--font-display);margin:0 0 18px"><span class="lang-en">Gameplay trailer</span><span class="lang-ru">Трейлер</span></h2>
<div style="position:relative">
<video aria-labelledby="trailer-title" style="display:block;width:100%;height:auto;background:#080815;border-radius:14px" width="1920" height="1080" playsinline controls preload="none" poster="<?php echo esc_url( $img_uri ); ?>climbup-action.jpg" src="<?php echo esc_url( $img_uri ); ?>climbup-trailer-60.mp4"></video>
<button type="button" aria-labelledby="trailer-title" style="position:absolute;inset:0;margin:auto;width:64px;height:64px;border:2px solid #ffffffb3;border-radius:50%;background:#130d26db;color:white;cursor:pointer;box-shadow:0 6px 20px #0005"><svg width="26" height="26" viewBox="0 0 24 24" fill="currentColor" style="display:block;margin:auto"><path d="M6 3L22 12 6 21Z"/></svg></button>
</div>
</section>
<script>
(()=>{
 const movie=document.querySelector('#climb-trailer video');
 const play=movie.nextElementSibling;
 play.onclick=()=>movie.play().catch(()=>{movie.controls=true;play.hidden=true});
 movie.addEventListener('play',()=>play.hidden=true);
 movie.addEventListener('ended',()=>play.hidden=false);
 document.getElementById('gamePlayBtn')?.addEventListener('click',()=>movie.pause());
 document.addEventListener('play',e=>{
   if(e.target===movie)document.querySelector('#cu-tech video')?.pause();
   else if(e.target.matches('#cu-tech video'))movie.pause();
 },true);
})();
</script>

