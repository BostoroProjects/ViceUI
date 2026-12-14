// Shared definitions. Only trusted, literal markup goes here; props are plain text.
window.ViceComponents=Object.freeze({
 'app-card':`<button data-slice="14" data-states id="{{id}}" class="card">
   <img data-field="icon" id="icon-{{id}}" data-src="{{icon}}">
   <b data-field="name" id="name-{{id}}">{{title}}</b>
   <small data-field="description" id="sub-{{id}}">{{subtitle}}</small>
   <i data-field="badge" data-hidden id="badge-{{id}}" class="badge"></i>
 </button>`,
 'shortcut':`<button data-slice="14" data-states id="rail-{{id}}"><img data-field="icon" id="mini-{{id}}" data-src="{{icon}}"></button>`,
 'action':`<button id="{{id}}" data-states data-slice="10" class="vice-action">{{label}}</button>`,
 'panel':`<section id="{{id}}" class="vice-panel" data-slice="18">
   <h2 id="{{id}}-heading">{{title}}</h2><slot></slot>
 </section>`
});
