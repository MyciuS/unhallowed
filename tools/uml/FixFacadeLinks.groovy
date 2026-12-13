import com.nomagic.magicdraw.core.Application
import com.nomagic.magicdraw.openapi.uml.ModelElementsManager
import com.nomagic.magicdraw.openapi.uml.PresentationElementsManager
import com.nomagic.magicdraw.openapi.uml.SessionManager
import com.nomagic.magicdraw.uml.symbols.paths.PathElement
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.AggregationKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Classifier
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Package as UmlPackage
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Property
import com.nomagic.uml2.ext.magicdraw.mdprofiles.Stereotype

import javax.swing.JOptionPane

// MagicDraw macro: tidies the links after AddFacadeAndBridge.groovy has run on the team model.
//   1. DungeonFacade._standardBuilder and _bossRushBuilder become plain attributes. As two associations
//      to the same IFloorBuilder they were drawn as two lines on top of each other.
//   2. Removes the links the facade replaced: World -> FloorDirector / IFloorBuilder / the floor
//      builders / IEnemyFactory, and LootDropper -> PickupFactory (relationships and attributes).
//   3. Removes duplicate symbols on the open diagram: the same relationship drawn twice.
// It lists everything first and asks before changing anything. Edit > Undo reverts it in one step.
//
// Run it like the other macro: open the team class diagram, lock the model for edit, then
// Tools > Macros > Organize Macros > Create (Groovy, this file) > Run. Commit Project when it looks right.
class FacadeLinkFixer {
    static final Map<String, List<String>> ALIASES = [
        World               : ['World'],
        LootDropper         : ['LootDropper'],
        DungeonFacade       : ['DungeonFacade'],
        FloorDirector       : ['FloorDirector'],
        IFloorBuilder       : ['IFloorBuilder'],
        StandardFloorBuilder: ['StandardFloorBuilder', 'StandarFloorBuilder', 'StandardBuilder'],
        BossRushFloorBuilder: ['BossRushFloorBuilder', 'BossRushBuilder'],
        IEnemyFactory       : ['IEnemyFactory', 'EnemyFactory'],
        PickupFactory       : ['PickupFactory'],
    ]

    Closure out = { String msg -> Application.getInstance().getGUILog().showMessage(msg) }
    Closure confirm = { String msg ->
        JOptionPane.showConfirmDialog(Application.getInstance().getMainFrame(), msg, 'Fix facade links',
            JOptionPane.OK_CANCEL_OPTION) == JOptionPane.OK_OPTION
    }

    def project
    Map<String, List> index = [:]
    Map<String, Object> found = [:]

    void run(project, diagram) {
        if (project == null) { out('Open the team project first.'); return }
        if (diagram == null) { out('Open the team class diagram (make it the active tab), then run the macro again.'); return }
        this.project = project
        indexModel()
        ALIASES.keySet().each { k -> def e = lookup(k); if (e) found[k] = e }
        def missing = ['World', 'LootDropper', 'DungeonFacade'].findAll { !found[it] }
        if (missing) { out("Couldn't find ${missing.join(', ')}. Run AddFacadeAndBridge.groovy first. Nothing was changed."); return }

        // 1. Builder associations that should be plain attributes.
        def builderEnds = found.DungeonFacade.getOwnedAttribute().findAll {
            it.getName() in ['_standardBuilder', '_bossRushBuilder'] && it.getAssociation() != null
        }
        // 2. Links the facade replaced.
        def replaced = ['FloorDirector', 'IFloorBuilder', 'StandardFloorBuilder', 'BossRushFloorBuilder', 'IEnemyFactory']
            .collect { found[it] }.findAll { it != null }
        def oldLinks = linksBetween(found.World, replaced)
        if (found.PickupFactory) oldLinks += linksBetween(found.LootDropper, [found.PickupFactory])
        // 3. The same relationship drawn more than once on this diagram (after 1 and 2 are removed).
        def gone = (builderEnds.collect { it.getAssociation() } + oldLinks.collect { it[0] })
        def extraSymbols = duplicatePaths(diagram).findAll { pe -> !gone.any { it.is(pe.getElement()) } }

        if (!builderEnds && !oldLinks && !extraSymbols) { out('Nothing to fix: no duplicate or replaced links found.'); return }
        def plan = []
        if (builderEnds) plan << "Turn into plain attributes of DungeonFacade (no line):\n  " + builderEnds.collect { "${it.getName()} : IFloorBuilder" }.join('\n  ')
        if (oldLinks) plan << 'Delete the links the facade replaced:\n  ' + oldLinks.collect { it[1] }.join('\n  ')
        if (extraSymbols) plan << "Remove ${extraSymbols.size()} duplicate line(s) from the diagram (the relationships stay):\n  " +
            extraSymbols.collect { describe(it) }.join('\n  ')
        def locked = ([diagram.getDiagram(), found.DungeonFacade, found.World, found.LootDropper] + oldLinks.collect { it[0] }).findAll { !it.isEditable() }
        if (locked) {
            out("These aren't locked for edit, so nothing was changed:\n  ${locked.collect { it.getHumanName() }.join('\n  ')}\n" +
                'Right-click the root model > Lock Elements for Edit Recursively, then run it again.')
            return
        }
        if (!confirm(plan.join('\n\n') + '\n\nGo ahead? (Edit > Undo reverts it.)')) { out('Cancelled, nothing was changed.'); return }

        def sm = SessionManager.getInstance()
        def mem = ModelElementsManager.getInstance()
        def pem = PresentationElementsManager.getInstance()
        sm.createSession(project, 'Fix facade links')
        try {
            extraSymbols.each { pem.deletePresentationElement(it) }
            builderEnds.each { end ->
                def assoc = end.getAssociation()
                end.setAssociation(null)
                end.setAggregation(AggregationKindEnum.NONE)
                mem.removeElement(assoc)
            }
            oldLinks.each { el, text -> if (!isRemoved(el)) mem.removeElement(el) }
            sm.closeSession(project)
        } catch (Throwable t) {
            sm.cancelSession(project)
            t.printStackTrace()
            out("Failed, nothing was changed: ${t}")
            return
        }
        out('Done:\n\n' + plan.join('\n\n') + '\n\nCheck the diagram, then Commit Project (Ctrl+K). Edit > Undo reverts it.')
    }

    // [element to delete, description] for every relationship or attribute from `src` to one of `targets`.
    List linksBetween(src, List targets) {
        def links = []
        def seen = Collections.newSetFromMap(new IdentityHashMap())
        def add = { el, String text -> if (seen.add(el)) links << [el, text] }
        src.getOwnedAttribute().findAll { a -> targets.any { it.is(a.getType()) } }.each { p ->
            def name = "${src.getName()}.${p.getName() ?: ''} : ${p.getType().getName()}"
            if (p.getAssociation() != null) add(p.getAssociation(), "${name} (association)")
            else add(p, "${name} (attribute)")
        }
        // Associations whose end on src's side isn't owned by src (typed by src, owned by the association).
        src.get_typedElementOfType().findAll { it instanceof Property && it.getAssociation() != null }.each { p ->
            def other = p.getAssociation().getMemberEnd().find { !it.is(p) }
            if (other != null && targets.any { it.is(other.getType()) }) add(p.getAssociation(), "${src.getName()} - ${other.getType().getName()} (association)")
        }
        src.get_directedRelationshipOfSource().findAll { r -> r.getTarget().any { t -> targets.any { it.is(t) } } }.each { r ->
            add(r, "${src.getName()} -> ${r.getTarget().collect { it.getName() }.join(', ')} (${r.getHumanType()})")
        }
        links
    }

    List duplicatePaths(diagram) {
        def byElement = new IdentityHashMap()
        def visit
        visit = { pe ->
            if (pe instanceof PathElement && pe.getElement() != null) byElement.computeIfAbsent(pe.getElement()) { [] } << pe
            pe.getPresentationElements().each { visit(it) }
        }
        diagram.getPresentationElements().each { visit(it) }
        byElement.values().findAll { it.size() > 1 }.collectMany { it.drop(1) }
    }

    static String describe(PathElement pe) {
        def ends = [pe.getClient(), pe.getSupplier()].collect { it?.getElement()?.getName() ?: '?' }
        "${ends[0]} - ${ends[1]} (${pe.getElement().getHumanType()})"
    }

    static boolean isRemoved(el) {
        try { el.isInvalid() } catch (Throwable ignored) { false }
    }

    void indexModel() {
        def primary = project.getPrimaryModel()
        def roots = [primary]
        try { roots += project.getModels().findAll { !it.is(primary) } } catch (Throwable ignored) { }
        roots.each { walk(it) }
    }

    void walk(e) {
        if (e instanceof Classifier && !(e instanceof Stereotype) && e.getName())
            index.computeIfAbsent(e.getName()) { [] } << e
        e.getOwnedElement().each { c -> if (c instanceof UmlPackage || c instanceof Classifier) walk(c) }
    }

    def lookup(String key) {
        for (String name : ALIASES[key] ?: [key]) if (index[name]) return index[name][0]
        null
    }
}

def activeProject = Application.getInstance().getProject()
new FacadeLinkFixer().run(activeProject, activeProject?.getActiveDiagram())
