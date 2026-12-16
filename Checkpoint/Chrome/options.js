const input=document.querySelector("input");
const api=globalThis.browser ?? chrome;
api.storage.local.get("name").then(({name})=>input.value=name||"");
document.querySelector("form").onsubmit=async e=>{
  e.preventDefault();
  await api.storage.local.set({name:input.value.trim()});
  document.getElementById("status").textContent="Saved";
};
