const h=require('../Produccion/helpers.cjs');
for(const [project,label]of [['Oficios','oficio-render-unit'],['Renderer','renderer-unit']]){
 const dll=h.path.join(h.repo,`tests/${project}/bin/Debug/net10.0/${project}.dll`);
 try{const output=h.execFileSync('dotnet',[dll,h.out,h.secrets['Rendering:ExecutablePath']],{encoding:'utf8',windowsHide:true,maxBuffer:4*1024*1024});h.fs.writeFileSync(h.path.join(h.out,label+'.txt'),output);console.log(output.trim());}
 catch(e){h.fs.writeFileSync(h.path.join(h.out,label+'-failure-private.txt'),String(e.stdout)+String(e.stderr));h.reportFailure(e);break;}
}
