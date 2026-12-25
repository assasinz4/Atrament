document.querySelector('button').onclick = async () => {
  const status = document.querySelector('[role=status]');
  try {
    const [tab] = await chrome.tabs.query({active:true,currentWindow:true});
    const [{result}] = await chrome.scripting.executeScript({target:{tabId:tab.id},func:()=>{
      if (!['https:', 'http:'].includes(location.protocol)) return null;
      const root = document.createElement('div');
      const selection = getSelection();
      if (selection && !selection.isCollapsed) root.append(selection.getRangeAt(0).cloneContents());
      else root.append((document.querySelector('article,main') || document.body).cloneNode(true));
      root.querySelectorAll('script,style,iframe,form,input,textarea,button,nav,template,noscript,svg,video,audio,object,embed,[hidden]').forEach(x=>x.remove());
      for (const node of root.querySelectorAll('*')) {
        const href=node.tagName==='A'?node.href:'';
        const img=node.tagName==='IMG'?node.src:'';
        for (const attribute of [...node.attributes]) node.removeAttribute(attribute.name);
        if (/^https?:\/\//i.test(href)) node.setAttribute('href',href);
        if (img) {
          if (/^data:image\/(png|jpeg);base64,/i.test(img) && img.length < 1500000) node.src=img;
          else node.replaceWith(document.createTextNode(' '+img+' '));
        }
      }
      if (root.innerHTML.length>4000000) return null;
      return ['AtramentClip/1',document.title.replace(/[\r\n]/g,' '),location.href,root.innerHTML].join('\n');
    }});
    if (!result) throw Error();
    await navigator.clipboard.writeText(result);
    status.textContent='Kopyalandı. Atrament → Araçlar → Web kırpıcı ile gözden geçirin.';
  } catch { status.textContent='Kopyalanamadı. Normal bir web sayfasında daha küçük bir seçim deneyin.'; }
};
