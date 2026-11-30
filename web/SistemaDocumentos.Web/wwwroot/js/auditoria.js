(() => {
    'use strict';const root=document.getElementById('auditApp');if(!root)return;
    const $=id=>document.getElementById(id),base=root.dataset.apiBaseUrl,esc=x=>String(x??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;');
    const date=x=>String(x||'').replace('T',' ').slice(0,19)+' UTC';let page=1,cutoff=null,busy=false,applied=null;
    const notice=e=>{$('auditNotice').hidden=false;$('auditNotice').textContent=e.message||e;};
    async function get(route){const r=await SistemaDocsUI.fetch(base+route,{credentials:'include',cache:'no-store'});const d=await r.json().catch(()=>null);if(!r.ok)throw new Error(d?.detail||`No se pudo consultar (${r.status}).`);return d;}
    async function load(){if(busy)return;busy=true;root.setAttribute('aria-busy','true');$('auditNotice').hidden=true;
        $('auditRows').innerHTML='<tr><td colspan="7">Consultando eventos…</td></tr>';
        $('auditPrevious').disabled=$('auditNext').disabled=true;
        try{const q=applied?new URLSearchParams(applied):new URLSearchParams({tamano:$('auditSize').value});
            if(!applied){
            for(const [key,id]of[['usuario','auditUser'],['accion','auditAction'],['entidad','auditEntity'],['resultado','auditResult'],['buscar','auditSearch']])if($(id).value)q.set(key,$(id).value);
            for(const [key,id]of[['desde','auditFrom'],['hasta','auditTo']])if($(id).value)q.set(key,$(id).value+':00Z');applied=q.toString();}
            q.set('pagina',String(page));if(cutoff)q.set('corte',cutoff);
            const d=await get('/api/auditoria?'+q);cutoff=d.corte;
            $('auditRows').innerHTML=d.items.map(x=>`<tr><td>${esc(date(x.fechaUtc))}</td><td>${esc(x.usuario)}</td><td>${esc(x.accion)}</td><td>${esc(x.entidad)}</td><td class="text-break">${esc(x.referencia)}</td><td>${esc(x.resultado)}</td><td><button type="button" class="btn btn-light btn-sm" data-source="${esc(x.fuente)}" data-event="${x.id}">Ver</button></td></tr>`).join('')||'<tr><td colspan="7">No hay eventos con estos filtros.</td></tr>';
            $('auditPage').textContent=`Página ${page} · ${d.total} eventos`;$('auditPrevious').disabled=page<=1;$('auditNext').disabled=page*d.tamano>=d.total;
            $('auditCutoff').textContent='Corte de consulta: '+date(cutoff)+'. Actualiza los filtros para incluir actividad posterior.';
        }catch(e){$('auditRows').innerHTML='<tr><td colspan="7">La auditoría no está disponible. Actualiza la consulta para reintentar.</td></tr>';$('auditPage').textContent='Consulta no disponible';$('auditCutoff').textContent='';notice(e);}finally{busy=false;root.setAttribute('aria-busy','false');}}
    $('auditRows').addEventListener('click',async e=>{const b=e.target.closest('[data-event]');if(!b)return;try{const d=await get(`/api/auditoria/${encodeURIComponent(b.dataset.source)}/${b.dataset.event}`),x=d.evento;
        $('auditDetailTitle').textContent=x.accion;const fields={'Fecha UTC':date(x.fechaUtc),'Usuario':x.usuario,'Módulo':x.entidad,'Referencia':x.referencia,'Resultado':x.resultado,'Fuente':x.fuente,...d.datos};
        $('auditDetail').innerHTML='<dl>'+Object.entries(fields).map(([k,v])=>`<dt>${esc(k)}</dt><dd>${esc(v)}</dd>`).join('')+'</dl>';bootstrap.Modal.getOrCreateInstance($('auditDetailModal')).show();}catch(e){notice(e);}});
    $('auditFilters').addEventListener('submit',e=>{e.preventDefault();if(busy)return;page=1;cutoff=null;applied=null;load();});$('auditClear').addEventListener('click',()=>{if(busy)return;$('auditFilters').reset();page=1;cutoff=null;applied=null;load();});
    $('auditPrevious').addEventListener('click',()=>{if(!busy){page--;load();}});$('auditNext').addEventListener('click',()=>{if(!busy){page++;load();}});
    $('auditSearch').value=new URLSearchParams(location.search).get('buscar')||'';
    get('/api/auditoria/opciones').then(d=>{
        $('auditUser').insertAdjacentHTML('beforeend',d.usuarios.map(x=>`<option value="${esc(x.id)}">${esc(x.email)}</option>`).join(''));
        for(const [id,key]of[['auditAction','acciones'],['auditEntity','entidades'],['auditResult','resultados']])$(id).insertAdjacentHTML('beforeend',d[key].map(x=>`<option value="${esc(x)}">${esc(x)}</option>`).join(''));return load();
    }).catch(e=>{notice(e);root.setAttribute('aria-busy','false');});
})();
