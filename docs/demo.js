"use strict";
const $ = selector => document.querySelector(selector);
const palette = ["#191d24","#117047","#ffd445","#1d4092","#bb2c34","#773da3","#8bd2f1","#fff"];
const names = ["电子邮件","浏览器","日历","笔记","音乐","截图","计算器","等待"];
const actions = ["打开收件箱","打开常用网站","查看今日日程","新建一条笔记","打开音乐播放器","启动截屏工具","打开计算器","让电脑睡眠"];
const keys = ["电子邮件","快捷键 1","快捷键 2","快捷键 3","快捷键 4","快捷键 5","快捷键 6","等待"];
function part(host, tag, i) {
  const child = document.createElement(tag);
  child.style.setProperty("--color",palette[i]);
  if ([2,6,7].includes(i)) child.className = "light";
  host.appendChild(child);
  return child;
}

const caps = names.map((name,i) => {
  $("#key").add(new Option(keys[i],i));
  document.querySelectorAll(".tape").forEach(t => {
    const text = document.createElement("span");
    text.textContent = name;
    part(t,"b",i).appendChild(text);
  });
  const button = part($(".caps"),"button",i);
  button.type = "button";
  button.addEventListener("click", () => choose(i));
  button.addEventListener("keydown", event => {
    if (!["ArrowRight","ArrowLeft","Home","End"].includes(event.key)) return;
    event.preventDefault();
    const next = event.key === "Home" ? 0 : event.key === "End" ? 7 :
      (i + (event.key === "ArrowRight" ? 1 : 7)) % 8;
    choose(next);
    caps[next].focus();
  });
  return button;
});

let current = 2;
let cycle;
const labels = names.slice();
const reduced = matchMedia("(prefers-reduced-motion: reduce)");
function describe(i,label) {
  return (keys[i] === label ? label : keys[i]+" · "+label)+" · "+actions[i];
}
function updateLabel() {
  const label = labels[current].trim() || names[current];
  document.querySelectorAll(".tape").forEach(t => {
    const span = t.children[current].firstChild;
    span.textContent = label;
    const size = Array.from(label).reduce((n,c) => n+(c.codePointAt(0)>127 ? 2 : 1),0);
    span.style.fontSize = (size > 8 ? 8/size : 1) + "em";
  });
  caps[current].setAttribute("aria-label",describe(current,label));
  $("#result").textContent = label + "　/　" + actions[current];
  $(".indicator").style.backgroundColor = palette[current];
}
function stop() {
  clearInterval(cycle);
  cycle = undefined;
  $("#cycle").setAttribute("aria-pressed","false");
  $("#cycle span").textContent = "轮播演示";
}
function choose(i, auto = false) {
  if (!auto) stop();
  current = i;
  $("#key").value = i;
  $("#name").value = labels[i];
  caps.forEach((cap,j) => {
    cap.setAttribute("aria-pressed",j === i);
    if (!cap.hasAttribute("aria-label")) cap.setAttribute("aria-label",describe(j,names[j]));
  });
  updateLabel();
  if (!reduced.matches) {
    caps[i].animate([{transform:"translateY(0)"},{transform:"translateY(5%)"},{transform:"translateY(0)"}],220);
  }
}
$("#key").onchange = e => choose(+e.target.value);
$("#name").onfocus = stop;
$("#key").onfocus = stop;
$(".tip a").onclick = stop;
const previewTape = $(".instrument .tape");
function edit() {
  previewTape.hidden = false;
  let count = 0, text = "";
  for (const char of $("#name").value) {
    count += char.codePointAt(0)>127 ? 2 : 1;
    if (count > 14) break;
    text += char;
  }
  $("#name").value = labels[current] = text;
  updateLabel();
}
$("#name").oninput = e => { if (!e.isComposing) edit(); };
$("#name").oncompositionend = edit;
$("#reset").onclick = () => {
  previewTape.hidden = true;
  stop();
  names.forEach((n,i) => {
    labels[i] = n;
    caps[i].removeAttribute("aria-label");
    document.querySelectorAll(".tape").forEach(t => {
      t.children[i].firstChild.textContent = n;
      t.children[i].firstChild.style.fontSize = "";
    });
  });
  choose(2);
};
$("#cycle").onclick = () => {
  if (cycle) return stop();
  $("#cycle").setAttribute("aria-pressed","true");
  $("#cycle span").textContent = "暂停演示";
  const next = () => choose((current + 1) % 8, true);
  next();
  cycle = setInterval(next,2100);
};
document.addEventListener("visibilitychange", () => { if (document.hidden) stop(); });
function setColor(color) {
  previewTape.hidden = false;
  $("#color").setAttribute("aria-pressed",color);
  $("#mono").setAttribute("aria-pressed",!color);
  document.querySelectorAll(".tape").forEach(t => t.classList.toggle("mono",!color));
}
$("#color").onclick = () => setColor(true);
$("#mono").onclick = () => setColor(false);
$("#rotate").onclick = () => {
  previewTape.hidden = false;
  const strip = $("#label");
  strip.getAnimations().forEach(anim => anim.cancel());
  if (reduced.matches) {
    strip.animate([{opacity:.4},{opacity:1}],180);
    return;
  }
  const ruler = $(".dimension");
  ruler.getAnimations().forEach(anim => anim.cancel());
  ruler.animate([{opacity:0},{opacity:0,offset:.86},{opacity:1}],2600);
  strip.animate([
    {transform:"translateY(62%) rotate(-90deg) scale(.39)", opacity:0},
    {transform:"translateY(62%) rotate(-90deg) scale(.39)", opacity:1, offset:.10},
    {transform:"translateY(62%) rotate(-90deg) scale(.39)", offset:.35},
    {transform:"translateY(-86%) rotate(0) scale(.88)", offset:.82},
    {transform:"none"}
  ],{duration:2600,easing:"cubic-bezier(.4,0,.25,1)"});
};
choose(current);

// Without scripting every package stays reachable in its own section.
const platforms = $(".platforms");
const systems = Array.from(platforms.querySelectorAll("button"));
function showSystem(id) {
  systems.forEach(button => {
    const panel = document.getElementById(button.getAttribute("aria-controls"));
    const on = panel.id === id;
    button.setAttribute("aria-pressed",on);
    panel.hidden = !on;
  });
}
for (const button of systems) {
  button.onclick = () => {
    const id = button.getAttribute("aria-controls");
    showSystem(id);
    if (location.protocol.startsWith("http")) history.replaceState(null, "", "#" + id);
  };
}
const hostOS = navigator.userAgentData?.platform || navigator.platform || "";
const preferred = /mac/i.test(hostOS) ? "macOS" :
  /linux/i.test(hostOS) && !/Android/i.test(navigator.userAgent) ? "linux" : "windows";
function fromAnchor() {
  const id = location.hash.slice(1);
  if (systems.some(button => button.getAttribute("aria-controls") === id)) {
    showSystem(id);
    platforms.scrollIntoView();
  }
}
platforms.hidden = false;
showSystem(preferred);
fromAnchor();
window.addEventListener("hashchange",fromAnchor);

function switchAppearance(dark) {
  if ($("#night").getAttribute("aria-pressed") === String(dark)) return;
  $("#day").setAttribute("aria-pressed",!dark);
  $("#night").setAttribute("aria-pressed",dark);
  document.querySelectorAll(".shot").forEach(link => {
    const file = link.getAttribute("href").replace(/(-dark)?\.png$/, dark ? "-dark.png" : ".png");
    link.setAttribute("href",file);
    link.querySelector("img").setAttribute("src",file);
  });
  const active = $(".systems article:not([hidden]) .shot img");
  if (!reduced.matches && active) active.animate([{opacity:.65},{opacity:1}],180);
}
$("#day").onclick = () => switchAppearance(false);
$("#night").onclick = () => switchAppearance(true);
