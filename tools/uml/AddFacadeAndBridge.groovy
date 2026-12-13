import com.nomagic.magicdraw.core.Application
import com.nomagic.magicdraw.openapi.uml.PresentationElementsManager
import com.nomagic.magicdraw.openapi.uml.SessionManager
import com.nomagic.magicdraw.uml.symbols.paths.PathElement
import com.nomagic.magicdraw.uml.symbols.shapes.ShapeElement
import com.nomagic.uml2.ext.jmi.helpers.CoreHelper
import com.nomagic.uml2.ext.jmi.helpers.ModelHelper
import com.nomagic.uml2.ext.jmi.helpers.StereotypesHelper
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.AggregationKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Classifier
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Package as UmlPackage
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.ParameterDirectionKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.VisibilityKindEnum
import com.nomagic.uml2.ext.magicdraw.mdprofiles.Stereotype

import java.awt.Point
import java.awt.Rectangle

// MagicDraw macro: adds the Facade and Bridge patterns to the team model and to the open class diagram.
//
// It reuses the classes the team model already has (World, LootDropper, FloorDirector, the floor
// builders, IEnemyFactory, PickupFactory), so nothing is duplicated, and creates only:
//   - package "Facade" with DungeonFacade
//   - package "Bridge" with HudWidget, MinimapWidget, BossBarWidget, ICanvas, RaylibCanvas, SvgCanvas
//   - the associations World -> DungeonFacade and LootDropper -> DungeonFacade
// The two new package frames are drawn to the right of everything on the diagram; drag them into place.
//
// How to run (Teamwork Cloud project):
//   1. Open the team class diagram so it is the active tab.
//   2. Containment tree: right-click the root model > Lock Elements for Edit Recursively.
//   3. Tools > Macros > Organize Macros > Add: language Groovy, file = this script. Run it.
//   4. Check the result; Edit > Undo (up to twice) reverts the whole macro. Then Commit Project (Ctrl+K).
//
// If it can't find one of the existing classes it stops and changes nothing: add the name your
// model uses to ALIASES below and run it again.
class FacadeBridgeImporter {
    // Names to look for, in order, for each class this macro connects to.
    static final Map<String, List<String>> ALIASES = [
        World               : ['World'],
        LootDropper         : ['LootDropper'],
        FloorDirector       : ['FloorDirector'],
        IFloorBuilder       : ['IFloorBuilder'],
        StandardFloorBuilder: ['StandardFloorBuilder', 'StandarFloorBuilder', 'StandardBuilder'],
        BossRushFloorBuilder: ['BossRushFloorBuilder', 'BossRushBuilder'],
        IEnemyFactory       : ['IEnemyFactory', 'EnemyFactory'],
        PickupFactory       : ['PickupFactory'],
        // Only used as parameter types / extra links; created as plain types if missing.
        Floor               : ['Floor'],
        Room                : ['Room'],
        Enemy               : ['Enemy'],
        EventBus            : ['EventBus'],
        RoomKind            : ['RoomKind'],
        int                 : ['int', 'Integer'],
        float               : ['float', 'Real', 'Float'],
        bool                : ['bool', 'boolean', 'Boolean'],
        string              : ['string', 'String'],
    ]
    static final List<String> REQUIRED = ['World', 'LootDropper', 'FloorDirector', 'IFloorBuilder',
                                          'StandardFloorBuilder', 'BossRushFloorBuilder', 'IEnemyFactory', 'PickupFactory']

    Closure out = { String msg -> Application.getInstance().getGUILog().showMessage(msg) }

    def project, ef, pem
    Map<String, List> index = [:]      // name -> classifiers with that name, primary model first
    Map<String, Object> found = [:]    // ALIASES key -> existing element
    Map<String, Object> created = [:]  // name -> element this macro created
    List paths = []                    // [relationship, client, supplier] to draw
    List<String> notes = []
    def parent, typesPkg

    void run(project, diagram) {
        if (project == null) { out('Open the team project first.'); return }
        if (diagram == null) { out('Open the team class diagram (make it the active tab), then run the macro again.'); return }
        this.project = project
        ef = project.getElementsFactory()
        pem = PresentationElementsManager.getInstance()

        indexModel()
        if (index['DungeonFacade'] || index['HudWidget']) {
            out('DungeonFacade or HudWidget is already in this project, so the patterns look added already. Nothing was changed.')
            return
        }
        ALIASES.keySet().each { k -> def e = lookup(k); if (e) found[k] = e }
        def missing = REQUIRED.findAll { !found[it] }.collect { "${it} (looked for ${ALIASES[it].join(', ')})" }
        if (missing) {
            out("Couldn't find these classes, so nothing was changed:\n  ${missing.join('\n  ')}\n" +
                'Add the name your model uses to ALIASES at the top of the macro and run it again.')
            return
        }
        parent = parentPackage()
        def locked = [diagram.getDiagram(), parent, found.World, found.LootDropper].findAll { !it.isEditable() }
        if (locked) {
            out("These aren't locked for edit, so nothing was changed:\n  ${locked.collect { nameOf(it) }.join('\n  ')}\n" +
                'Right-click the root model in the Containment tree > Lock Elements for Edit Recursively, then run it again.')
            return
        }

        def sm = SessionManager.getInstance()
        sm.createSession(project, 'Add Facade and Bridge patterns')
        try {
            def facade = buildFacade()
            def bridge = buildBridge()
            draw(diagram, [facade, bridge])
            sm.closeSession(project)
        } catch (Throwable t) {
            sm.cancelSession(project)
            t.printStackTrace()
            out("Failed, nothing was changed: ${t}")
            return
        }
        try {
            sm.createSession(project, 'Remove duplicate facade and bridge lines')
            int removed = removeDuplicateLines(diagram)
            sm.closeSession(project)
            if (removed) notes << "Removed ${removed} line(s) MagicDraw had drawn twice."
        } catch (Throwable t) {
            sm.cancelSession(project)
            notes << "Couldn't check for lines drawn twice: ${t}. Run FixFacadeLinks.groovy to clean them up."
        }
        oldLinks()
        out("Added the Facade and Bridge packages under ${nameOf(parent)} and drew them to the right of the diagram.\n" +
            "Drag the two frames into place, check the result, then Commit Project (Ctrl+K). Edit > Undo (up to twice) reverts all of it.\n\n" +
            notes.join('\n'))
    }

    // ------------------------------------------------------------------ Facade

    Map buildFacade() {
        def pkg = newPackage(parent, 'Facade')
        def f = newClass(pkg, 'DungeonFacade')
        CoreHelper.setComment(f, 'FACADE: one entry point to the dungeon subsystems. World and LootDropper ' +
            'ask it for a floor, the enemies of a room or the reward for clearing it, and never touch ' +
            'FloorDirector, the floor builders, IEnemyFactory or PickupFactory themselves.')
        attr(f, '-', 'HeartChance', 'float', [isStatic: true, readOnly: true, init: '0.4f'])
        assoc(pkg, f, found.FloorDirector, '_director', '-', AggregationKindEnum.COMPOSITE)
        // Plain attributes: as two associations to the same IFloorBuilder they'd be drawn on top of each other.
        // The «create» links to the two concrete builders below show the relationship instead.
        attr(f, '-', '_standardBuilder', 'IFloorBuilder', [readOnly: true])
        attr(f, '-', '_bossRushBuilder', 'IFloorBuilder', [readOnly: true])
        attr(f, '-', '_rng', 'Random')
        op(f, '+', 'DungeonFacade', [['rng', 'Random', '0..1']])
        op(f, '+', 'CreateFloor', [['number', 'int']], 'Floor')
        op(f, '+', 'SpawnEnemies', [['floor', 'Floor'], ['room', 'Room']], 'Enemy', [retMult: '*'])
        op(f, '+', 'DropClearReward', [['floor', 'Floor'], ['room', 'Room']])
        use(f, found.StandardFloorBuilder, true)
        use(f, found.BossRushFloorBuilder, true)
        use(f, found.IEnemyFactory, false)
        use(f, found.PickupFactory, false)

        // The two clients.
        assoc(pkg, found.World, f, '_dungeon', '-', AggregationKindEnum.COMPOSITE)
        assoc(pkg, found.LootDropper, f, '_dungeon', '-', AggregationKindEnum.SHARED)
        def ctor = found.LootDropper.getOwnedOperation().find { it.getName() == 'LootDropper' }
        if (ctor == null) ctor = op(found.LootDropper, '+', 'LootDropper', [])
        [['events', 'EventBus'], ['dungeon', 'DungeonFacade']].each { n, ty ->
            if (!ctor.getOwnedParameter().any { it.getName() == n }) param(ctor, n, ty, ParameterDirectionKindEnum.IN, null)
        }
        notes << 'Facade: added World._dungeon, LootDropper._dungeon and the LootDropper(events, dungeon) parameters.'
        [pkg: pkg, rows: [[f]]]
    }

    // ------------------------------------------------------------------ Bridge

    Map buildBridge() {
        def pkg = newPackage(parent, 'Bridge')

        def canvas = newInterface(pkg, 'ICanvas')
        canvas.setAbstract(true) // MagicDraw flags a classifier with abstract operations that isn't abstract itself
        CoreHelper.setComment(canvas, 'BRIDGE, the Implementor: the drawing primitives a HudWidget is built from, one implementation per device.')
        canvasOps(canvas, true)

        def hud = newClass(pkg, 'HudWidget', true)
        CoreHelper.setComment(hud, 'BRIDGE, the Abstraction: knows what to show from a Snapshot, passes every shape to its ICanvas.')
        attr(hud, '+', 'X', 'int', [readOnly: true])
        attr(hud, '+', 'Y', 'int', [readOnly: true])
        assoc(pkg, hud, canvas, 'Canvas', '#', AggregationKindEnum.SHARED)
        op(hud, '#', 'HudWidget', [['canvas', 'ICanvas'], ['x', 'int'], ['y', 'int']])
        op(hud, '+', 'Draw', [['snapshot', 'Snapshot']], null, [isAbstract: true])
        op(hud, '#', 'DrawCenteredText', [['text', 'string'], ['centerX', 'int'], ['y', 'int'], ['size', 'int'],
                                          ['color', 'Color'], ['shadow', 'bool']])

        def minimap = widget(pkg, 'MinimapWidget', hud, '140', 'Config.HudHeight')
        if (found.RoomKind) use(minimap, found.RoomKind, false)
        def bossBar = widget(pkg, 'BossBarWidget', hud, '360', 'TitleHeight + BarHeight + 2')

        def raylib = newClass(pkg, 'RaylibCanvas')
        realize(raylib, canvas)
        canvasOps(raylib, false)

        def svg = newClass(pkg, 'SvgCanvas')
        realize(svg, canvas)
        attr(svg, '-', '_shapes', 'StringBuilder', [readOnly: true])
        attr(svg, '+', 'Width', 'int', [readOnly: true])
        attr(svg, '+', 'Height', 'int', [readOnly: true])
        op(svg, '+', 'SvgCanvas', [['width', 'int'], ['height', 'int'], ['background', 'Color']])
        canvasOps(svg, false)
        op(svg, '+', 'ToSvg', [], 'string')

        [pkg: pkg, rows: [[hud, canvas], [minimap, bossBar, raylib, svg]]]
    }

    def widget(pkg, String name, hud, String width, String height) {
        def w = newClass(pkg, name)
        generalize(w, hud)
        attr(w, '+', 'Width', 'int', [isStatic: true, readOnly: true, init: width])
        attr(w, '+', 'Height', 'int', [isStatic: true, readOnly: true, init: height])
        op(w, '+', name, [['canvas', 'ICanvas'], ['x', 'int'], ['y', 'int']])
        op(w, '+', 'Draw', [['snapshot', 'Snapshot']])
        w
    }

    void canvasOps(owner, boolean isAbstract) {
        op(owner, '+', 'FillRect', [['x', 'int'], ['y', 'int'], ['width', 'int'], ['height', 'int'], ['color', 'Color']], null, [isAbstract: isAbstract])
        op(owner, '+', 'DrawText', [['text', 'string'], ['x', 'int'], ['y', 'int'], ['size', 'int'], ['color', 'Color']], null, [isAbstract: isAbstract])
        op(owner, '+', 'MeasureText', [['text', 'string'], ['size', 'int']], 'int', [isAbstract: isAbstract])
    }

    // ----------------------------------------------------------------- drawing

    void draw(diagram, List parts) {
        def bounds = diagram.getPresentationElements().collect { it.getBounds() }.findAll { it != null }
        int x = bounds ? bounds.collect { it.x + it.width }.max() + 150 : 50
        int y = bounds ? bounds.collect { it.y }.min() : 50
        parts.each { part -> y = drawPackage(diagram, part, x, y) + 80 }
        paths.each { rel, client, supplier ->
            if (pathsOf(diagram, rel)) return  // MagicDraw already drew it (it can add new relationships' lines itself)
            def from = shapeOf(diagram, client), to = shapeOf(diagram, supplier)
            if (from && to) pem.createPathElement(rel, from, to)
            else notes << "Not drawn (not on this diagram): ${nameOf(client)} -> ${nameOf(supplier)}"
        }
    }

    // Lays the package's classes out in rows inside its frame and returns the frame's bottom edge.
    // MagicDraw only sizes a class box once the session closes, so the layout uses an estimate.
    // The frame is sized first: reshaping it after the classes are in would move them.
    int drawPackage(diagram, Map part, int x, int y) {
        int gapX = 60, gapY = 80, pad = 30, top = 50
        def sizes = part.rows.collect { row -> row.collect { estimate(it) } }
        int width = sizes.collect { row -> row.sum { it[0] } + gapX * (row.size() - 1) }.max() + 2 * pad
        int height = top + sizes.collect { row -> row.collect { it[1] }.max() }.sum() + gapY * (sizes.size() - 1) + pad
        def frame = pem.createShapeElement(part.pkg, diagram, false)
        pem.reshapeShapeElement(frame, new Rectangle(x, y, width, height))
        int cy = y + top
        part.rows.eachWithIndex { row, r ->
            int cx = x + pad
            row.eachWithIndex { el, i ->
                pem.createShapeElement(el, frame, false, new Point(cx, cy))
                cx += sizes[r][i][0] + gapX
            }
            cy += sizes[r].collect { it[1] }.max() + gapY
        }
        y + height
    }

    // Rough [width, height] of a class box: about 5.6 px per character of its longest line, 13 px per member.
    List<Integer> estimate(el) {
        def attrs = el.getOwnedAttribute().findAll { it.getAssociation() == null }
        def ops = el.getOwnedOperation()
        def typeName = { t -> t?.getName() ?: '' }
        def lines = [el.getName()] +
            attrs.collect { a -> "+${a.getName()} : ${typeName(a.getType())}${a.getDefaultValue() ? ' = ' + a.getDefaultValue().getValue() : ''}" } +
            ops.collect { o ->
                def ps = o.getOwnedParameter()
                def ins = ps.findAll { it.getDirection() != ParameterDirectionKindEnum.RETURN }.collect { "${it.getName()} : ${typeName(it.getType())}" }
                def ret = ps.find { it.getDirection() == ParameterDirectionKindEnum.RETURN }
                "+${o.getName()}( ${ins.join(', ')} )${ret ? ' : ' + typeName(ret.getType()) : ''}"
            }
        int w = Math.max(140, (int) (lines.collect { it.length() }.max() * 5.6) + 30)
        int h = 40 + 13 * (attrs.size() + ops.size()) + (attrs ? 18 : 0) + (ops ? 18 : 0)
        [w, h]
    }

    List pathsOf(diagram, element) {
        def hits = []
        def visit
        visit = { pe ->
            if (pe instanceof PathElement && pe.getElement().is(element)) hits << pe
            pe.getPresentationElements().each { visit(it) }
        }
        diagram.getPresentationElements().each { visit(it) }
        hits
    }

    // Drops extra lines for this macro's relationships, in case MagicDraw drew some itself as well.
    int removeDuplicateLines(diagram) {
        int removed = 0
        paths.each { rel, client, supplier ->
            pathsOf(diagram, rel).drop(1).each { pem.deletePresentationElement(it); removed++ }
        }
        removed
    }

    def shapeOf(diagram, element) {
        def hit = null
        def visit
        visit = { pe ->
            if (hit != null) return
            if (pe instanceof ShapeElement && pe.getElement().is(element)) { hit = pe; return }
            pe.getPresentationElements().each { visit(it) }
        }
        diagram.getPresentationElements().each { visit(it) }
        hit
    }

    // Links the facade replaces; the macro leaves them for you to delete.
    void oldLinks() {
        try {
            def subsystems = ['FloorDirector', 'IFloorBuilder', 'StandardFloorBuilder', 'BossRushFloorBuilder', 'IEnemyFactory']
                .collect { found[it] }
            def old = []
            found.World.getOwnedAttribute().findAll { p -> subsystems.any { it.is(p.getType()) } }
                .each { old << "World.${it.getName()} : ${it.getType().getName()}" }
            [[found.World, subsystems], [found.LootDropper, [found.PickupFactory]]].each { src, targets ->
                src.get_directedRelationshipOfSource().findAll { r -> r.getTarget().any { t -> targets.any { it.is(t) } } }.each { r ->
                    old << "${src.getName()} -> ${r.getTarget().collect { it.getName() }.join(', ')} (${r.getHumanType()})"
                }
            }
            if (old) notes << "From before the facade, now go through DungeonFacade (delete them):\n  ${old.join('\n  ')}"
        } catch (Throwable t) {
            notes << "Couldn't check for the old World/LootDropper links: ${t}"
        }
    }

    // ------------------------------------------------------------------- model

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
        for (String name : ALIASES[key] ?: [key]) {
            def hits = index[name]
            if (!hits) continue
            if (hits.size() > 1 && key in REQUIRED) notes << "Several '${name}' in the model, used ${nameOf(hits[0])}."
            return hits[0]
        }
        null
    }

    // New packages go next to the package FloorDirector is in (e.g. next to "Builder").
    def parentPackage() {
        def home = found.FloorDirector.getOwner()
        (!home.is(project.getPrimaryModel()) && home.getOwner() instanceof UmlPackage) ? home.getOwner() : home
    }

    def type(String name) {
        if (created[name]) return created[name]
        if (found[name]) return found[name]
        def hit = lookup(name)
        if (hit) return (found[name] = hit)
        if (typesPkg == null) typesPkg = newPackage(parent, 'Types')
        def dt = ef.createDataTypeInstance()
        dt.setName(name)
        dt.setOwner(typesPkg)
        notes << "Created type ${name} in package Types (not found in the model)."
        created[name] = dt
    }

    def newPackage(owner, String name) {
        def p = ef.createPackageInstance(); p.setName(name); p.setOwner(owner); p
    }

    def newClass(pkg, String name, boolean isAbstract = false) {
        def c = ef.createClassInstance(); c.setName(name); c.setOwner(pkg)
        if (isAbstract) c.setAbstract(true)
        created[name] = c
    }

    def newInterface(pkg, String name) {
        def i = ef.createInterfaceInstance(); i.setName(name); i.setOwner(pkg)
        created[name] = i
    }

    def attr(owner, String vis, String name, String typeName, Map o = [:]) {
        def p = ef.createPropertyInstance()
        p.setName(name)
        p.setType(type(typeName))
        p.setVisibility(visibility(vis))
        if (o.isStatic) p.setStatic(true)
        if (o.readOnly) p.setReadOnly(true)
        if (o.init) { def lit = ef.createLiteralStringInstance(); lit.setValue(o.init); p.setDefaultValue(lit) }
        owner.getOwnedAttribute().add(p)
        p
    }

    def op(owner, String vis, String name, List params, String ret = null, Map o = [:]) {
        def op = ef.createOperationInstance()
        op.setName(name)
        owner.getOwnedOperation().add(op)
        op.setVisibility(visibility(vis))
        if (o.isAbstract) op.setAbstract(true)
        params.each { p -> param(op, p[0], p[1], ParameterDirectionKindEnum.IN, p.size() > 2 ? p[2] : null) }
        if (ret) param(op, null, ret, ParameterDirectionKindEnum.RETURN, o.retMult)
        op
    }

    def param(op, String name, String typeName, direction, String mult) {
        def p = ef.createParameterInstance()
        if (name) p.setName(name)
        p.setType(type(typeName))
        p.setDirection(direction)
        op.getOwnedParameter().add(p)
        if (mult) CoreHelper.setMultiplicity(mult, p)
        p
    }

    // A navigable end owned by `owner` (so it shows in its attributes), the association owned by `pkg`.
    def assoc(pkg, owner, target, String name, String vis, aggregation) {
        def a = ef.createAssociationInstance()
        CoreHelper.setClientElement(a, owner)
        CoreHelper.setSupplierElement(a, target)
        a.setOwner(pkg)
        def e1 = CoreHelper.getFirstMemberEnd(a), e2 = CoreHelper.getSecondMemberEnd(a)
        if (e1.getType() == null && e2.getType() == null) { e1.setType(owner); e2.setType(target) }
        def end = (e1.getType().is(target) && !e2.getType().is(target)) ? e1 : e2
        def other = end.is(e1) ? e2 : e1
        ModelHelper.setNavigable(end, true)
        ModelHelper.setNavigable(other, false)
        if (!end.getOwner().is(owner)) owner.getOwnedAttribute().add(end)
        end.setName(name)
        end.setVisibility(visibility(vis))
        end.setAggregation(aggregation)
        CoreHelper.setMultiplicity('1', end)
        paths << [a, owner, target]
        end
    }

    def generalize(specific, general) {
        def g = ef.createGeneralizationInstance()
        CoreHelper.setClientElement(g, specific)
        CoreHelper.setSupplierElement(g, general)
        g.setOwner(specific)
        paths << [g, specific, general]
    }

    def realize(cls, iface) {
        def r = ef.createInterfaceRealizationInstance()
        CoreHelper.setClientElement(r, cls)
        CoreHelper.setSupplierElement(r, iface)
        r.setOwner(cls)
        paths << [r, cls, iface]
    }

    def use(from, to, boolean create) {
        def u = ef.createUsageInstance()
        CoreHelper.setClientElement(u, from)
        CoreHelper.setSupplierElement(u, to)
        u.setOwner(from.getOwner())
        if (create) {
            def st = StereotypesHelper.getStereotype(project, 'Create', null)
            if (st) StereotypesHelper.addStereotype(u, st) else u.setName('create')
        }
        paths << [u, from, to]
    }

    static VisibilityKindEnum visibility(String v) {
        v == '+' ? VisibilityKindEnum.PUBLIC : v == '#' ? VisibilityKindEnum.PROTECTED : VisibilityKindEnum.PRIVATE
    }

    static String nameOf(e) {
        try { e.getQualifiedName() ?: e.getHumanName() } catch (Throwable ignored) { e.getHumanName() }
    }
}

def activeProject = Application.getInstance().getProject()
new FacadeBridgeImporter().run(activeProject, activeProject?.getActiveDiagram())
