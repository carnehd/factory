// Faz o índice do lado a partir dos títulos da página. Não é preciso escrevê-lo à mão.
(function(){
  const indice=document.getElementById("indice"),usados={};
  document.querySelectorAll("main h1,main h2,main h3").forEach(function(t){
    if(!t.id) t.id=t.textContent.trim().toLowerCase().replace(/\s+/g,"-");
    if(usados[t.id]) t.id+="-"+(++usados[t.id]); else usados[t.id]=1;
    const a=document.createElement("a");
    a.href="#"+encodeURIComponent(t.id); a.textContent=t.textContent; a.className="n"+t.tagName[1];
    indice.appendChild(a);
  });
  if(location.hash){const e=document.getElementById(decodeURIComponent(location.hash.slice(1)));if(e) e.scrollIntoView();}
})();
