(() => {
    'use strict';
    const root=document.getElementById('usersApp');if(!root)return;
    const $=id=>document.getElementById(id),base=root.dataset.apiBaseUrl;
    const esc=x=>String(x??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;');
    const date=x=>x?x.replace('T',' ').slice(0,19)+' UTC':'Sin registro';
    let page=1,total=0,detail=null,busy=false;
    $('newUser').disabled=true;
    $('usersPrevious').disabled=$('usersNext').disabled=true;
    const modal=id=>bootstrap.Modal.getOrCreateInstance($(id));
    async function request(url,method='GET',body){const r=await SistemaDocsUI.fetch(base+url,{method,credentials:'include',cache:'no-store',headers:{'Content-Type':'application/json',...(method==='GET'?{}:{'X-SistemaDocs-Request':'1'})},...(body?{body:JSON.stringify(body)}:{})});const d=await r.json().catch(()=>null);if(!r.ok)throw new Error(d?.detail||d?.title||(r.status===401?'La sesión cambió; inicia sesión de nuevo.':`No se pudo completar (${r.status}).`));return d;}
    async function load(){root.setAttribute('aria-busy','true');try{
        $('usersNotice').hidden=true;
        $('usersRows').innerHTML='<tr><td colspan="5">Consultando cuentas…</td></tr>';
        $('usersPrevious').disabled=$('usersNext').disabled=true;
        const q=new URLSearchParams({pagina:String(page),tamano:'25'});for(const [key,id]of[['buscar','usersSearch'],['rol','usersRole'],['activo','usersState']])if($(id).value)q.set(key,$(id).value);
        const d=await request('/api/usuarios?'+q);total=d.total;
        $('usersRows').innerHTML=d.items.map(u=>`<tr><td>${esc(u.email)}${u.cuentaTecnica?'<small class="d-block">Cuenta técnica histórica</small>':''}</td><td>${esc(u.roles.join(', ')||'Sin acceso')}</td><td><span class="status-badge ${u.activo?'status-active':'status-inactive'}">${u.activo?'Activo':'Inactivo'}</span>${u.debeCambiarPassword?'<small class="d-block">Cambio de contraseña pendiente</small>':''}${u.bloqueadoHasta?'<small class="d-block">Bloqueo temporal</small>':''}</td><td>${esc(date(u.ultimoAccesoUtc))}</td><td><button type="button" class="btn btn-light btn-sm" data-user="${esc(u.id)}">Detalle / Administrar</button></td></tr>`).join('')||'<tr><td colspan="5">No hay cuentas con estos filtros.</td></tr>';
        $('usersPage').textContent=`Página ${page} · ${total} cuentas`;$('usersPrevious').disabled=page<=1;$('usersNext').disabled=page*25>=total;
    }catch(error){$('usersRows').innerHTML='<tr><td colspan="5">Las cuentas no están disponibles. Intenta buscar nuevamente.</td></tr>';$('usersPage').textContent='Consulta no disponible';throw error;}finally{root.setAttribute('aria-busy','false');}}
    const notice=e=>{$('usersNotice').hidden=false;$('usersNotice').textContent=e.message||e;};
    async function showDetail(id){detail=await request('/api/usuarios/'+encodeURIComponent(id));const u=detail;
        $('userDetailTitle').textContent=u.email;$('userDetail').innerHTML=`<dl class="row"><dt class="col-sm-4">Estado</dt><dd class="col-sm-8">${u.activo?'Activo':'Inactivo'}</dd><dt class="col-sm-4">Creación</dt><dd class="col-sm-8">${esc(date(u.creadoEnUtc))}</dd><dt class="col-sm-4">Último acceso</dt><dd class="col-sm-8">${esc(date(u.ultimoAccesoUtc))}</dd><dt class="col-sm-4">Cambio obligatorio</dt><dd class="col-sm-8">${u.debeCambiarPassword?'Sí':'No'}</dd><dt class="col-sm-4">Bloqueado hasta</dt><dd class="col-sm-8">${esc(date(u.bloqueadoHasta))}</dd></dl>`;
        $('userEditInstitution').value=String(u.institucionId??'');$('userEditGlobal').checked=u.accesoGlobalInstitucional===true;
        $('userEditGlobal').disabled=!u.roles.includes('Administrador');
        $('userActions').hidden=u.cuentaTecnica;$('userReset').hidden=u.id===root.dataset.currentUserId;$('userConfirmed').checked=false;$('userEditRole').value=u.roles[0]||'';$('userToggle').textContent=u.activo?'Desactivar':'Activar';$('userDetailError').textContent='';
        $('userAuditLink').href='/Auditoria?buscar='+encodeURIComponent(u.id);
        const history=await request('/api/auditoria?buscar='+encodeURIComponent(u.id)+'&tamano=25');$('userHistory').innerHTML=history.items.slice(0,8).map(x=>`<p class="small mb-2">${esc(date(x.fechaUtc))} · ${esc(x.accion)} · ${esc(x.usuario)} · ${esc(x.resultado)}</p>`).join('')||'<p>Sin eventos registrados.</p>';
        modal('userDetailModal').show();
    }
    async function secret(value,previous){
        const shown=$(previous).classList.contains('show');const hidden=shown?new Promise(resolve=>$(previous).addEventListener('hidden.bs.modal',resolve,{once:true})):Promise.resolve();modal(previous).hide();await hidden;
        $('userSecretEmail').textContent=value.usuario.email;$('userTemporaryPassword').value=value.passwordTemporal;modal('userSecretModal').show();
    }
    $('userSecretModal').addEventListener('hidden.bs.modal',()=>{$('userTemporaryPassword').value='';$('userSecretEmail').textContent='';});
    $('newUser').addEventListener('click',()=>{$('userCreateForm').reset();$('userRole').value='Consulta';$('userGlobal').disabled=true;$('userCreateError').textContent='';modal('userCreateModal').show();});
    $('userCreateForm').addEventListener('submit',async e=>{e.preventDefault();if(busy)return;busy=true;$('userCreateSave').disabled=true;try{const result=await request('/api/usuarios','POST',{email:$('userEmail').value.trim(),rol:$('userRole').value,activo:$('userActive').checked,institucionId:$('userInstitution').value?Number($('userInstitution').value):null,accesoGlobalInstitucional:$('userGlobal').checked,confirmarAccesoGlobal:$('userGlobal').checked});await secret(result,'userCreateModal');await load();}catch(e){$('userCreateError').textContent=e.message;}finally{busy=false;$('userCreateSave').disabled=false;}});
    $('usersRows').addEventListener('click',e=>{const b=e.target.closest('[data-user]');if(b)showDetail(b.dataset.user).catch(notice);});
    async function change(kind){if(busy||!detail)return;if(!$('userConfirmed').checked){$('userDetailError').textContent='Confirma explícitamente la operación.';return;}busy=true;
        const buttons=['userSaveRole','userToggle','userReset','userSaveInstitution'];buttons.forEach(id=>$(id).disabled=true);
        try{const body={version:detail.version,confirmado:true,...(kind==='roles'?{rol:$('userEditRole').value}:kind==='estado'?{activo:!detail.activo}:kind==='institucion'?{institucionId:$('userEditInstitution').value?Number($('userEditInstitution').value):null,accesoGlobalInstitucional:$('userEditGlobal').checked}:{})};const result=await request(`/api/usuarios/${encodeURIComponent(detail.id)}/${kind}`,'POST',body);
            if(detail.id===root.dataset.currentUserId){location.assign('/Cuenta/Login');return;}
            if(kind==='restablecer-password')await secret(result,'userDetailModal');else await showDetail(detail.id);await load();
        }catch(e){$('userDetailError').textContent=e.message;}finally{busy=false;buttons.forEach(id=>$(id).disabled=false);}}
    $('userSaveInstitution').addEventListener('click',()=>change('institucion'));
    $('userRole').addEventListener('change',()=>{if($('userRole').value!=='Administrador')$('userGlobal').checked=false;$('userGlobal').disabled=$('userRole').value!=='Administrador';});
    $('userSaveRole').addEventListener('click',()=>change('roles'));$('userToggle').addEventListener('click',()=>change('estado'));$('userReset').addEventListener('click',()=>change('restablecer-password'));
    $('usersFilters').addEventListener('submit',e=>{e.preventDefault();page=1;load().catch(notice);});$('usersPrevious').addEventListener('click',()=>{page--;load().catch(notice);});$('usersNext').addEventListener('click',()=>{page++;load().catch(notice);});
    request('/api/usuarios/roles').then(async roles=>{const options=roles.map(r=>`<option value="${esc(r)}">${esc(r)}</option>`).join('');$('usersRole').insertAdjacentHTML('beforeend',options);$('userRole').innerHTML=options;$('userEditRole').innerHTML=options;
        const institutions=await request('/api/usuarios/instituciones');const institutionOptions='<option value="">Sin asignación · acceso documental denegado</option>'+institutions.map(i=>`<option value="${i.id}" ${i.activa?'':'disabled'}>${esc(i.nombre)}${i.activa?'':' (inactiva)'}</option>`).join('');$('userInstitution').innerHTML=institutionOptions;$('userEditInstitution').innerHTML=institutionOptions;await load();
        $('newUser').disabled=false;
        const url=new URL(location.href);if(url.searchParams.get('openModal')==='nuevoUsuarioModal'){$('newUser').click();url.searchParams.delete('openModal');history.replaceState({},'',url);}
    }).catch(e=>{notice(e);root.setAttribute('aria-busy','false');$('usersRows').innerHTML='<tr><td colspan="5">No se pudo consultar las cuentas y roles. Recarga la página para reintentar.</td></tr>';});
})();
