"""Generate the shareable Hassa feature overview from reviewed slide content.

Usage: python docs/presentation/build_presentation.py
Dependency: python-pptx
"""

import html
import json
from pathlib import Path

from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.util import Inches, Pt


HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
DATA = json.loads((HERE / "content.json").read_text(encoding="utf-8"))
SLIDES = DATA["slides"]
TOTAL = len(SLIDES) + 1
COLORS = {
    "purple": "7257A8",
    "pink": "D82789",
    "ink": "242128",
    "tint": "F2EFF7",
    "paper": "FFFFFF",
    "white": "FFFFFF",
    "gray": "615D66",
    "line": "D5D1DB",
}


def escape(text):
    return html.escape(text, quote=True)


def source_caption(slide):
    names = "; ".join(Path(source).name for source in slide["sources"][:2])
    extra = len(slide["sources"]) - 2
    suffix = f"; +{extra} references in presenter notes" if extra > 0 else "; full paths in presenter notes"
    return "Sources: " + names + suffix + "."


def make_outline():
    lines = [
        "# Hassa Store — Backend Feature Presentation",
        "",
        DATA["subtitle"],
        "",
        f"Reviewed: {DATA['date']}",
        "",
        DATA["scope"],
        "",
        "Open `Hassa-Backend-Features.pptx` for the editable slides or "
        "`Hassa-Backend-Features.html` for browser presentation mode. "
        "Use the arrow keys to move between slides. The PowerPoint speaker notes "
        "contain explanations and source references.",
        "",
        "## 1. Hassa Store",
        "",
        DATA["subtitle"],
        "",
    ]
    for index, slide in enumerate(SLIDES, 2):
        lines.extend([f"## {index}. {slide['title']}", "", slide["intro"], ""])
        lines.extend(f"- **{title}:** {body}" for title, body in slide["cards"])
        lines.extend(["", slide["takeaway"], ""])
    lines.extend(["## Presenter notes and source references", ""])
    for index, slide in enumerate(SLIDES, 2):
        lines.extend([f"### Slide {index}: {slide['title']}", "", slide["notes"], ""])
        for source in slide["sources"]:
            lines.append(f"- [{source}](../../{source})")
        lines.append("")
    (HERE / "Hassa-Backend-Features.md").write_text("\n".join(lines), encoding="utf-8")


def make_html():
    pages = [f"""
    <section class="slide cover" aria-label="Slide 1: Hassa Store">
      <header><span class="brand">HASSA STORE</span><span>SYSTEM CAPABILITY REVIEW</span></header>
      <div class="cover-copy"><p class="eyebrow">TECHNICAL OVERVIEW / {escape(DATA['date'].upper())}</p>
      <h1>Backend capabilities<br>and system overview</h1>
      <p class="cover-sub">Customer services, transaction processing, and store administration</p></div>
      <div class="abstract"><h2>Abstract</h2><p>This document reviews the capabilities implemented in the Hassa Store backend, from customer access and product discovery to payments, fulfillment, delivery, and subscription activation. It also describes the administrative controls and supporting technical services.</p></div>
      <div class="cover-meta"><div><span>SUBJECT</span><p>Hassa Store backend</p></div><div><span>EVIDENCE</span><p>Source code and repository documentation</p></div><div><span>COVERAGE</span><p>21 capability sections</p></div></div>
      <p class="scope-note">Scope: implementation review. Live provider operation has not been verified for this presentation.</p>
      <footer><span>HASSA / BACKEND DOCUMENTATION</span><span>01 / {TOTAL:02}</span></footer>
    </section>"""]
    for index, slide in enumerate(SLIDES, 2):
        cards = "".join(
            f'<article class="card"><span class="card-index">{index-1:02}.{n}</span><h3>{escape(title)}</h3><p>{escape(body)}</p></article>'
            for n, (title, body) in enumerate(slide["cards"], 1)
        )
        pages.append(f"""
        <section class="slide" aria-label="Slide {index}: {escape(slide['title'])}">
          <header><span class="brand">HASSA STORE</span><span>SYSTEM CAPABILITY REVIEW</span></header>
          <div class="heading"><p class="eyebrow">{index-1:02} / {escape(slide['section'].upper())}</p><h2>{escape(slide['title'])}</h2><p class="intro">{escape(slide['intro'])}</p></div>
          <div class="table-heading"><span>REF.</span><span>CAPABILITY</span><span>IMPLEMENTED BEHAVIOR</span></div>
          <div class="cards">{cards}</div>
          <div class="takeaway"><strong>Operational note</strong><p>{escape(slide['takeaway'])}</p></div>
          <p class="sources">{escape(source_caption(slide))}</p>
          <footer><span>REPOSITORY REVIEW / {escape(DATA['date'].upper())}</span><span>{index:02} / {TOTAL:02}</span></footer>
        </section>""")
    template = """<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Hassa Store — Backend Features</title>
<style>
:root{--purple:#7257A8;--pink:#D82789;--ink:#242128;--paper:#fff;--gray:#615d66;--line:#d5d1db;--tint:#f2eff7}
*{box-sizing:border-box}body{margin:0;background:#e5e4e7;color:var(--ink);font-family:Arial,Helvetica,sans-serif}
#stage{position:relative;width:1280px;height:720px;transform-origin:top left}
#viewport{position:relative;margin:auto;overflow:hidden;outline:1px solid #c8c4cf}
.slide{position:absolute;inset:0;width:1280px;height:720px;background:var(--paper);padding:34px 64px;display:none}
.slide:before{content:'';position:absolute;left:0;top:0;width:100%;height:6px;background:var(--purple)}
.slide:after{content:'';position:absolute;right:0;top:0;width:96px;height:6px;background:var(--pink)}
.slide.active{display:block}header{display:flex;justify-content:space-between;align-items:center;font-size:11px;letter-spacing:1.6px;color:var(--gray);padding-bottom:17px;border-bottom:1px solid var(--ink)}
.brand{font-size:14px;letter-spacing:2px;font-weight:bold;color:var(--purple)}
.heading{margin-top:22px}.eyebrow{font-size:11px;letter-spacing:1.7px;color:var(--purple);font-weight:bold;margin:0 0 12px}
.heading h2{font-family:Georgia,'Times New Roman',serif;color:var(--ink);font-size:34px;font-weight:normal;line-height:1.15;letter-spacing:-.5px;margin:0 0 13px}
.intro{font-family:Georgia,'Times New Roman',serif;font-size:18px;line-height:1.4;color:var(--gray);margin:0}
.table-heading{position:absolute;top:218px;left:64px;right:64px;display:grid;grid-template-columns:72px 300px 1fr;padding:11px 0;border-top:2px solid var(--purple);border-bottom:1px solid var(--line);font-size:10px;letter-spacing:1.6px;color:var(--gray)}
.cards{position:absolute;top:253px;left:64px;right:64px;display:grid;grid-template-rows:repeat(4,72px)}
.card{display:grid;grid-template-columns:72px 300px 1fr;align-items:start;padding:15px 0;border-bottom:1px solid var(--line)}
.card-index{color:var(--purple);font-family:'Courier New',monospace;font-size:13px;padding-top:3px}
.card h3{font-size:17px;line-height:1.35;margin:0;padding-right:28px;font-weight:bold}
.card p{font-size:17px;line-height:1.4;margin:0;color:var(--gray);padding-right:8px}
.takeaway{position:absolute;left:64px;right:64px;top:565px;border-left:3px solid var(--pink);padding:4px 0 4px 18px;display:grid;grid-template-columns:180px 1fr;gap:0;font-size:16px;line-height:1.4}
.takeaway strong{font-size:12px;letter-spacing:.4px;padding-top:4px}.takeaway p{margin:0;font-family:Georgia,'Times New Roman',serif}
.sources{position:absolute;left:64px;right:64px;top:626px;margin:0;font-size:10px;line-height:1.4;color:var(--gray)}
footer{position:absolute;bottom:26px;left:64px;right:64px;display:flex;justify-content:space-between;border-top:1px solid var(--ink);padding-top:12px;font-size:10px;letter-spacing:1.2px;color:var(--gray)}
.cover-copy{margin-top:43px}h1{font-family:Georgia,'Times New Roman',serif;font-size:55px;line-height:1.08;letter-spacing:-1px;font-weight:normal;margin:0 0 18px;color:var(--ink)}
.cover-sub{font-family:Georgia,'Times New Roman',serif;font-size:20px;color:var(--gray);margin:0}
.abstract{margin-top:35px;border-top:2px solid var(--purple);padding-top:18px;display:grid;grid-template-columns:175px 1fr}
.abstract h2{font-family:Georgia,'Times New Roman',serif;font-size:23px;font-weight:normal;margin:0}.abstract p{font-family:Georgia,'Times New Roman',serif;font-size:19px;line-height:1.55;margin:0;max-width:925px}
.cover-meta{position:absolute;top:512px;left:64px;right:64px;display:grid;grid-template-columns:1fr 1.5fr 1fr;border-top:1px solid var(--line);border-bottom:1px solid var(--line)}
.cover-meta>div{padding:15px 20px;border-right:1px solid var(--line)}.cover-meta>div:first-child{padding-left:0}.cover-meta>div:last-child{border:0}.cover-meta span{font-size:10px;letter-spacing:1.5px;color:var(--purple)}.cover-meta p{font-size:15px;margin:8px 0 0}
.scope-note{position:absolute;top:609px;left:64px;right:64px;font-size:11px;color:var(--gray);margin:0}
#controls{display:flex;align-items:center;justify-content:center;gap:12px;padding:20px 10px;font-size:14px;color:var(--gray)}
button,select{font:inherit;border:1px solid #aaa5b1;background:var(--paper);color:var(--purple);border-radius:0;padding:9px 13px;cursor:pointer}button:focus-visible,select:focus-visible{outline:3px solid var(--pink);outline-offset:3px}button:disabled{opacity:.4;cursor:default}
#position{min-width:57px;text-align:center}#help{text-align:center;font-size:12px;color:var(--gray);margin:0 12px 20px}
#notes{max-width:1080px;margin:0 auto 30px;padding:20px 25px;background:var(--paper);border:1px solid var(--line);color:var(--gray);line-height:1.6}#notes[hidden]{display:none}#notes h3{color:var(--purple);margin:0 0 8px}#notes p{margin:0 0 12px}#notes a{color:var(--purple);word-break:break-word}
body{padding-top:24px}body:fullscreen{padding-top:0;background:#e5e4e7}body:fullscreen #controls{padding:10px}body:fullscreen #help{display:none}
@media(max-width:700px){#controls{flex-wrap:wrap;gap:7px;padding:12px 8px}#jump{max-width:180px}body{padding-top:12px}}
@page{size:13.333333in 7.5in;margin:0}
@media print{html,body{margin:0;padding:0;background:white}#viewport{margin:0;width:1280px!important;height:auto!important;overflow:visible;box-shadow:none}#stage{transform:none!important;width:1280px;height:auto}.slide{display:block!important;position:relative;break-after:page;page-break-after:always;-webkit-print-color-adjust:exact;print-color-adjust:exact}.slide:last-child{break-after:auto;page-break-after:auto}#controls,#help,#notes{display:none!important}}
</style></head><body>
<main id="viewport" aria-label="Hassa backend presentation"><div id="stage">__PAGES__</div></main>
<nav id="controls" aria-label="Presentation controls"><button id="prev" aria-label="Previous slide">← Previous</button><span id="position" aria-live="polite"></span><button id="next" aria-label="Next slide">Next →</button><select id="jump" aria-label="Go to slide"></select><button id="notes-toggle" aria-expanded="false" aria-controls="notes">Presenter notes</button><button id="fullscreen">Full screen</button><button id="print">Print / PDF</button></nav>
<p id="help">Arrow keys to navigate · Home / End to jump · N for notes · F for full screen · Works offline</p>
<aside id="notes" hidden></aside>
<script>
const content=__DATA__;
const slides=Array.from(document.querySelectorAll('.slide'));
const entries=[{title:'Hassa Store',notes:content.scope,sources:[]},...content.slides];
const jump=document.getElementById('jump'), notes=document.getElementById('notes');
entries.forEach((s,i)=>{const o=document.createElement('option');o.value=i;o.textContent=`${String(i+1).padStart(2,'0')} / ${s.title}`;jump.append(o)});
let current=0;
function show(i){current=Math.max(0,Math.min(slides.length-1,i));slides.forEach((s,n)=>{s.classList.toggle('active',n===current);s.setAttribute('aria-hidden',n===current?'false':'true')});jump.value=current;document.getElementById('position').textContent=`${current+1} / ${slides.length}`;document.getElementById('prev').disabled=current===0;document.getElementById('next').disabled=current===slides.length-1;notes.replaceChildren();const title=document.createElement('h3');title.textContent=entries[current].title;const p=document.createElement('p');p.textContent=entries[current].notes;notes.append(title,p);const ul=document.createElement('ul');entries[current].sources.forEach(src=>{const li=document.createElement('li'),a=document.createElement('a');a.href='../../'+src;a.textContent=src;li.append(a);ul.append(li)});notes.append(ul);location.hash=String(current+1)}
function resize(){const controls=150;const scale=Math.max(.1,Math.min((innerWidth-32)/1280,(innerHeight-controls)/720,1.5));const v=document.getElementById('viewport');v.style.width=1280*scale+'px';v.style.height=720*scale+'px';document.getElementById('stage').style.transform=`scale(${scale})`}
function toggleNotes(){notes.hidden=!notes.hidden;document.getElementById('notes-toggle').setAttribute('aria-expanded',String(!notes.hidden))}
async function fullscreen(){try{if(document.fullscreenElement)await document.exitFullscreen();else await document.body.requestFullscreen()}catch(e){document.getElementById('help').textContent='Full screen is unavailable in this browser. Use its full-screen menu instead.'}}
document.getElementById('prev').onclick=()=>show(current-1);document.getElementById('next').onclick=()=>show(current+1);jump.onchange=()=>show(Number(jump.value));document.getElementById('print').onclick=()=>print();document.getElementById('fullscreen').onclick=fullscreen;document.getElementById('notes-toggle').onclick=toggleNotes;
addEventListener('keydown',e=>{if(/INPUT|SELECT|TEXTAREA|BUTTON/.test(e.target.tagName))return;if(['ArrowRight','PageDown',' '].includes(e.key)){e.preventDefault();show(current+1)}else if(['ArrowLeft','PageUp'].includes(e.key)){e.preventDefault();show(current-1)}else if(e.key==='Home'){e.preventDefault();show(0)}else if(e.key==='End'){e.preventDefault();show(slides.length-1)}else if(e.key.toLowerCase()==='n')toggleNotes();else if(e.key.toLowerCase()==='f')fullscreen()});
addEventListener('resize',resize);addEventListener('fullscreenchange',resize);addEventListener('hashchange',()=>{const n=Number(location.hash.slice(1));if(Number.isInteger(n)&&n>=1&&n<=slides.length&&n-1!==current)show(n-1)});show(Math.max(0,(Number(location.hash.slice(1))||1)-1));resize();
</script></body></html>"""
    document = template.replace("__PAGES__", "\n".join(pages)).replace(
        "__DATA__", json.dumps(DATA, ensure_ascii=True).replace("</", "<\\/")
    )
    (HERE / "Hassa-Backend-Features.html").write_text(document, encoding="utf-8")


def rgb(name):
    return RGBColor.from_string(COLORS.get(name, name))


def rect(slide, x, y, w, h, fill, border=None):
    shape = slide.shapes.add_shape(
        MSO_SHAPE.RECTANGLE,
        Inches(x), Inches(y), Inches(w), Inches(h),
    )
    shape.fill.solid()
    shape.fill.fore_color.rgb = rgb(fill)
    if border:
        shape.line.color.rgb = rgb(border)
    else:
        shape.line.fill.background()
    return shape


def textbox(slide, text, x, y, w, h, size, color="ink", bold=False, font="Arial"):
    box = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = box.text_frame
    tf.clear()
    tf.word_wrap = True
    tf.margin_left = tf.margin_right = 0
    tf.margin_top = tf.margin_bottom = 0
    for index, line in enumerate(text.split("\n")):
        p = tf.paragraphs[0] if index == 0 else tf.add_paragraph()
        p.text = line
        p.font.name = font
        p.font.size = Pt(size)
        p.font.bold = bold
        p.font.color.rgb = rgb(color)
        p.space_after = Pt(0)
        p.line_spacing = 1.12
    return box


def background(slide, color):
    slide.background.fill.solid()
    slide.background.fill.fore_color.rgb = rgb(color)


def paper_frame(slide, page):
    background(slide, "paper")
    rect(slide, 0, 0, 13.333333, .0625, "purple")
    rect(slide, 12.333333, 0, 1, .0625, "pink")
    textbox(slide, "HASSA STORE", .67, .36, 4, .25, 11, "purple", True)
    textbox(slide, "SYSTEM CAPABILITY REVIEW", 9.75, .38, 2.95, .22, 9, "gray")
    rect(slide, .67, .74, 12, .01, "ink")
    rect(slide, .67, 6.94, 12, .01, "ink")
    label = "HASSA / BACKEND DOCUMENTATION" if page == 1 else f"REPOSITORY REVIEW / {DATA['date'].upper()}"
    textbox(slide, label, .67, 7.10, 10.8, .2, 8, "gray")
    textbox(slide, f"{page:02} / {TOTAL:02}", 12.0, 7.10, .65, .2, 8, "gray")


def make_pptx():
    deck = Presentation()
    deck.slide_width, deck.slide_height = Inches(13.333333), Inches(7.5)
    deck.core_properties.title = "Hassa Store — Backend Capabilities and System Overview"
    deck.core_properties.subject = DATA["subtitle"]
    deck.core_properties.author = "Hassa Store"
    deck.core_properties.keywords = "Hassa, backend, features, overview"
    slide = deck.slides.add_slide(deck.slide_layouts[6])
    paper_frame(slide, 1)
    textbox(slide, f"TECHNICAL OVERVIEW / {DATA['date'].upper()}", .67, 1.2, 10, .22, 9, "purple", True)
    textbox(slide, "Backend capabilities\nand system overview", .67, 1.62, 11.8, 1.45, 40, font="Georgia")
    textbox(slide, "Customer services, transaction processing, and store administration", .67, 3.10, 12, .4, 16, "gray", font="Georgia")
    rect(slide, .67, 3.72, 12, .02, "purple")
    textbox(slide, "Abstract", .67, 3.97, 1.6, .4, 19, font="Georgia")
    textbox(slide, "This document reviews the capabilities implemented in the Hassa Store backend, from customer access and product discovery to payments, fulfillment, delivery, and subscription activation. It also describes the administrative controls and supporting technical services.", 2.50, 3.95, 9.9, 1.13, 15, font="Georgia")
    rect(slide, .67, 5.35, 12, .01, "line")
    rect(slide, .67, 6.19, 12, .01, "line")
    for title, body, x, w in [
        ("SUBJECT", "Hassa Store backend", .67, 3.25),
        ("EVIDENCE", "Source code and repository documentation", 4.20, 4.65),
        ("COVERAGE", "21 capability sections", 9.29, 3.38),
    ]:
        textbox(slide, title, x, 5.52, w, .2, 8, "purple")
        textbox(slide, body, x, 5.83, w, .25, 11)
    rect(slide, 4.00, 5.35, .01, .84, "line")
    rect(slide, 9.09, 5.35, .01, .84, "line")
    textbox(slide, "Scope: implementation review. Live provider operation has not been verified for this presentation.", .67, 6.40, 12, .28, 9, "gray")
    slide.notes_slide.notes_text_frame.text = DATA["scope"]

    for index, data in enumerate(SLIDES, 2):
        slide = deck.slides.add_slide(deck.slide_layouts[6])
        paper_frame(slide, index)
        textbox(slide, f"{index-1:02} / {data['section'].upper()}", .67, .99, 12, .22, 9, "purple", True)
        textbox(slide, data["title"], .67, 1.33, 12.0, .53, 26, font="Georgia")
        textbox(slide, data["intro"], .67, 1.96, 12, .38, 14, "gray", font="Georgia")
        rect(slide, .67, 2.43, 12, .02, "purple")
        for label, x, w in [("REF.", .67, .65), ("CAPABILITY", 1.42, 2.95), ("IMPLEMENTED BEHAVIOR", 4.55, 8.12)]:
            textbox(slide, label, x, 2.56, w, .2, 8, "gray")
        rect(slide, .67, 2.82, 12, .01, "line")
        for card_index, (title, body) in enumerate(data["cards"]):
            y = 2.83 + card_index*.74
            textbox(slide, f"{index-1:02}.{card_index+1}", .67, y+.18, .68, .3, 10, "purple", font="Courier New")
            textbox(slide, title, 1.42, y+.15, 2.85, .50, 13, bold=True)
            textbox(slide, body, 4.55, y+.15, 8.02, .51, 13, "gray")
            rect(slide, .67, y+.73, 12, .01, "line")
        rect(slide, .67, 6.04, .03, .43, "pink")
        textbox(slide, "Operational note", .86, 6.10, 1.75, .25, 10, bold=True)
        textbox(slide, data["takeaway"], 2.75, 6.07, 9.89, .46, 12, font="Georgia")
        textbox(slide, source_caption(data), .67, 6.65, 12, .22, 8, "gray")
        slide.notes_slide.notes_text_frame.text = (
            data["notes"] + "\n\nSource references (repository-relative):\n" + "\n".join(data["sources"])
        )
    deck.save(HERE / "Hassa-Backend-Features.pptx")


def validate_sources():
    missing = sorted({source for slide in SLIDES for source in slide["sources"] if not (ROOT / source).exists()})
    if missing:
        raise ValueError(f"Missing source references: {missing}")
    if any(len(slide["cards"]) != 4 for slide in SLIDES):
        raise ValueError("Every content slide must have four cards.")


if __name__ == "__main__":
    validate_sources()
    make_outline()
    make_html()
    make_pptx()
    print(f"Generated {TOTAL} slides in PowerPoint, HTML, and Markdown at {HERE}")
