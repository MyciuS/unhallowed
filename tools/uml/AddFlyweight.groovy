import com.nomagic.magicdraw.core.Application
import com.nomagic.magicdraw.esi.EsiUtils
import com.nomagic.magicdraw.openapi.uml.ModelElementsManager
import com.nomagic.magicdraw.openapi.uml.PresentationElementsManager
import com.nomagic.magicdraw.openapi.uml.SessionManager
import com.nomagic.magicdraw.properties.BooleanProperty
import com.nomagic.magicdraw.properties.PropertyID
import com.nomagic.magicdraw.properties.PropertyManager
import com.nomagic.magicdraw.uml.DiagramTypeConstants
import com.nomagic.magicdraw.uml.symbols.layout.Layouting
import com.nomagic.magicdraw.uml.symbols.shapes.ShapeElement
import com.nomagic.task.EmptyProgressStatus
import com.nomagic.uml2.ext.jmi.helpers.CoreHelper
import com.nomagic.uml2.ext.jmi.helpers.ModelHelper
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.AggregationKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Classifier
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.NamedElement
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Package as UmlPackage
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.ParameterDirectionKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.VisibilityKindEnum
import com.nomagic.uml2.ext.magicdraw.mdprofiles.Stereotype

import java.awt.Point
import java.awt.Rectangle

// MagicDraw macro: adds the Flyweight pattern (shared tear sprites) to the team's Teamwork Cloud model, and
// before/after class diagrams for State and Flyweight. Run it once, with the team project open.
//   - package "Flyweight" under "patterns": TearSprite, TearSpriteFactory, Renderer, TearView, drawn as a frame
//     to the right of the State frame on the "patterns" class diagram
//   - package "Prieš ir po diagramos" next to "patterns", with State and Flyweight "prieš" / "po" diagrams;
//     the classes as they were before each pattern are in its "prieš" subpackages
// It locks only the packages and the diagram it adds to, and stops if somebody else holds them.
// Needs AddState.groovy's result. Edit > Undo reverts it; Commit Project (Ctrl+K) publishes it and releases the locks.
class FlyweightImporter {
    static final String ROOT = 'real shit nebent destytojas sakys kazka kito'

    def project, ef, pem, types, home
    Map<String, List> index = [:]
    Map<String, Object> made = [:]
    List notes = []

    void run(project) {
        def out = { String m -> Application.getInstance().getGUILog().showMessage(m) }
        if (project == null) { out('Open the team project first.'); return }
        this.project = project
        ef = project.getElementsFactory()
        pem = PresentationElementsManager.getInstance()

        def root = child(project.getPrimaryModel(), ROOT)
        def patterns = root ? child(root, 'patterns') : null
        def main = project.getDiagrams().find { it.getName() == 'patterns' && it.getDiagram().getOwner().is(patterns) }
        if (!main || !child(patterns, 'State')) { out('This is not the team model with the State package; nothing was changed.'); return }
        if (child(patterns, 'Flyweight')) { out('There is already a Flyweight package; nothing was changed.'); return }
        types = child(patterns, 'Types')
        def needed = [root, patterns, types, main.getDiagram()]
        EsiUtils.getLockService(project)?.lockElements(needed, false, new EmptyProgressStatus())
        def locked = needed.findAll { !it.isEditable() }
        if (locked) { out("Could not lock ${locked.collect { it.getHumanName() }}; nothing was changed."); return }
        main.ensureLoaded()
        walk(project.getPrimaryModel())

        def sm = SessionManager.getInstance()
        def diagrams = []
        sm.createSession(project, 'Add Flyweight pattern')
        try {
            home = newPackage(patterns, 'Flyweight')
            def flyweight = buildFlyweight()
            drawFrame(main, flyweight)
            def folder = newPackage(root, 'Prieš ir po diagramos')
            diagrams << diagram(folder, 'Flyweight - prieš', flyweightBefore(newPackage(folder, 'Flyweight prieš')))
            diagrams << diagram(folder, 'Flyweight - po', [els: flyweight.els, rels: flyweight.rels,
                note: 'Po Flyweight: TearSprite yra vienos rūšies ašaros paveikslėlis. Jo laukai (intrinsic) nesikeičia ir yra bendri visoms vienodoms ašaroms. Vieta (X, Y – extrinsic) lieka TearView ir perduodama į Draw(position). TearSpriteFactory kiekvieną paveikslėlį nupiešia tik vieną kartą.'])
            diagrams << diagram(folder, 'State - prieš', stateBefore(newPackage(folder, 'State prieš')))
            diagrams << diagram(folder, 'State - po', stateAfter(patterns))
            sm.closeSession(project)
        } catch (Throwable t) {
            sm.cancelSession(project)
            def trace = new StringWriter()
            t.printStackTrace(new PrintWriter(trace))
            out("Failed, nothing was changed: ${trace.toString().take(1200)}")
            return
        }
        diagrams.each { d -> try { d.open(); Layouting.layout(d) } catch (Throwable t) { notes << "Layout of ${d.getName()}: ${t}" } }
        main.open()
        out("Added Flyweight to \"patterns\" and four before/after diagrams. Check them, then Commit Project (Ctrl+K).\n" + notes.join('\n'))
    }

    // -------------------------------------------------------------- patterns

    Map buildFlyweight() {
        def sprite = cls(home, 'TearSprite', 'FLYWEIGHT pattern, the Flyweight: the picture of one kind of tear. Only intrinsic state, shared by every tear that looks the same.')
        def factory = cls(home, 'TearSpriteFactory', 'FLYWEIGHT pattern, the Flyweight Factory: paints a sprite the first time it is asked for, then returns the same object.')
        def renderer = cls(home, 'Renderer', 'FLYWEIGHT pattern, the Client: asks the factory for a sprite and passes it the position of the tear.')
        def view = cls(home, 'TearView', 'One tear in the snapshot. X and Y are the extrinsic state of the flyweight.')
        attr(sprite, '-', '_pixels', 'Color[]')
        attr(sprite, '-', '_centre', 'Vector2')
        attr(sprite, '-', '_texture', 'Texture2D')
        [['Radius', 'byte'], ['FromEnemy', 'bool'], ['Width', 'int'], ['Height', 'int'], ['Bytes', 'int']].each { n, t -> attr(sprite, '+', n, t) }
        op(sprite, '~', 'TearSprite', [['radius', 'byte'], ['fromEnemy', 'bool']])
        op(sprite, '+', 'Draw', [['position', 'Vector2']])
        op(sprite, '+', 'Unload', [])
        op(sprite, '-', 'Paint', [['shadowRadius', 'float']], 'Color[]')
        op(sprite, '-', 'Upload', [], 'Texture2D')
        attr(factory, '+', 'Count', 'int')
        attr(factory, '+', 'Bytes', 'int')
        op(factory, '+', 'Get', [['radius', 'byte'], ['fromEnemy', 'bool']], 'TearSprite')
        op(renderer, '+', 'Draw', [['s', 'Snapshot'], ['localPlayerId', 'int']]).setStatic(true)
        [['X', 'short'], ['Y', 'short'], ['Radius', 'byte'], ['FromEnemy', 'bool']].each { n, t -> attr(view, '+', n, t) }
        def rels = [compose(renderer, factory, 'TearSprites', '1'), compose(factory, sprite, '_sprites', '0..*'),
                    use(renderer, sprite), use(renderer, view)]
        [els: [renderer, view, factory, sprite], rels: rels]
    }

    Map flyweightBefore(pkg) {
        def renderer = cls(pkg, 'Renderer', null, false), raylib = cls(pkg, 'Raylib', null, false)
        attr(renderer, '-', 'TearBlue', 'Color').setStatic(true)
        attr(renderer, '-', 'TearRed', 'Color').setStatic(true)
        op(renderer, '+', 'Draw', [['s', 'Snapshot'], ['localPlayerId', 'int']]).setStatic(true)
        op(renderer, '-', 'DrawTear', [['t', 'TearView']]).setStatic(true)
        op(raylib, '+', 'DrawCircleV', [['center', 'Vector2'], ['radius', 'float'], ['color', 'Color']]).setStatic(true)
        def view = made.TearView
        [els: [renderer, raylib, view], rels: [use(renderer, raylib, pkg), use(renderer, view, pkg)],
         note: 'Prieš Flyweight: Renderer kiekvieną ašarą kiekviename kadre piešė iš trijų apskritimų, net jei dešimtys ašarų atrodė vienodai. Jei kiekviena ašara turėtų savo paveikslėlį, 1000 ašarų užimtų 2,3 MB vienodų pikselių.']
    }

    Map stateBefore(pkg) {
        def enemy = cls(pkg, 'Enemy', null, false), boss = cls(pkg, 'MonstroEnemy', null, false)
        enemy.setAbstract(true)
        def movement = index['IMovementStrategy'][0], attack = index['IAttackStrategy'].find { it.getOwner().getName() == 'Strategy' }
        [['Hp', 'float'], ['MaxHp', 'float'], ['Height', 'float'], ['JustLanded', 'bool']].each { n, t -> attr(enemy, '+', n, t) }
        attr(enemy, '-', '_movement', movement)
        attr(enemy, '-', '_attacks', attack)
        op(enemy, '+', 'SetBehaviour', [['movement', movement], ['attacks', attack]])
        op(enemy, '+', 'TakeDamage', [['amount', 'float']])
        op(enemy, '#', 'OnDamaged', [])
        op(enemy, '+', 'Update', [['world', 'World'], ['dt', 'float']])
        attr(boss, '-', '_enraged', 'bool')
        op(boss, '#', 'OnDamaged', [])
        def g = ef.createGeneralizationInstance()
        CoreHelper.setClientElement(g, boss)
        CoreHelper.setSupplierElement(g, enemy)
        g.setOwner(boss)
        [els: [movement, attack, enemy, boss], rels: [[g, boss, enemy], use(enemy, movement, pkg), use(enemy, attack, pkg)],
         note: 'Prieš State: bosas turėjo dvi fazes ir vėliavą _enraged tarp jų. OnDamaged() vieną kartą sukeisdavo strategijas, kai lieka mažiau nei pusė gyvybių. Grįžti į ankstesnę fazę ar keisti fazę pagal laiką ar nusileidimą nebuvo galima; kiekviena nauja fazė būtų dar viena vėliava ir dar vienas if.']
    }

    // The elements the AddState macro made, with the relationships they already have.
    Map stateAfter(patterns) {
        def pkg = child(patterns, 'State')
        def els = pkg.getOwnedElement().findAll { it instanceof Classifier && it.getName() }.toList()
        def boss = child(child(patterns, 'Composite'), 'MonstroEnemy')
        def state = els.find { it.getName() == 'IMonstroState' }
        def rels = els.findAll { it.getName() ==~ /Monstro\w+State/ }.collect { c ->
            def r = c.getOwnedElement().find { it.getHumanType() == 'Interface Realization' }
            r ? [r, c, state] : null
        }
        def link = boss.getOwnedAttribute().find { it.getName() == 'State' }?.getAssociation()
        if (link) rels << [link, boss, state]
        [els: [boss] + els, rels: rels.findAll { it },
         note: 'Po State: MonstroEnemy (Context) laiko vieną IMonstroState. Įėjusi būsena (Enter) duoda bosui tos fazės judėjimo ir atakų strategijas, o Update() pati nusprendžia, kada pereiti į kitą būseną (ChangeState). Perėjimai – būsenų diagramoje „Monstro fight“.']
    }

    // -------------------------------------------------------------- diagrams

    void drawFrame(view, Map part) {
        def shapes = view.getPresentationElements()
        def state = shapes.find { it instanceof ShapeElement && it.getElement() instanceof UmlPackage && it.getElement().getName() == 'State' }?.getBounds()
        int x = state ? state.x + state.width + 80 : shapes.collect { it.getBounds() }.findAll { it }.collect { it.x + it.width }.max() + 80
        int y = state ? state.y : 50
        def frame = pem.createShapeElement(home, view, false)
        pem.reshapeShapeElement(frame, new Rectangle(x, y, 760, 470))
        def at = [Renderer: [30, 50], TearView: [480, 50], TearSpriteFactory: [30, 220], TearSprite: [390, 220]]
        def drawn = [:]
        part.els.each { e -> def (dx, dy) = at[e.getName()]; drawn[e] = shape(e, frame, new Point(x + dx, y + dy)) }
        part.rels.each { rel, from, to -> pem.createPathElement(rel, drawn[from], drawn[to]) }
    }

    def diagram(owner, String name, Map part) {
        def d = ModelElementsManager.getInstance().createDiagram(DiagramTypeConstants.UML_CLASS_DIAGRAM, owner)
        d.setName(name)
        def view = project.getDiagram(d)
        view.open()
        def drawn = [:]
        int x = 60
        part.els.each { e -> drawn[e] = shape(e, view, new Point(x, 80)); x += 320 }
        part.rels.each { rel, from, to -> if (drawn[from] && drawn[to]) pem.createPathElement(rel, drawn[from], drawn[to]) }
        def note = ef.createCommentInstance()
        note.setBody(part.note)
        note.setOwner(owner)
        def box = pem.createShapeElement(note, view, false, new Point(60, 500))
        pem.reshapeShapeElement(box, new Rectangle(60, 500, 340, 150))
        view
    }

    def shape(e, parent, Point at) {
        def s = pem.createShapeElement(e, parent, false, at)
        def props = new PropertyManager() // interfaces hide their attributes by default
        props.addProperty(new BooleanProperty(PropertyID.SUPPRESS_CLASS_ATTRIBUTES, false))
        pem.setPresentationElementProperties(s, props)
        s
    }

    // ----------------------------------------------------------------- model

    static child(owner, String name) { owner.getOwnedElement().find { it instanceof NamedElement && it.getName() == name } }

    void walk(e) {
        if (e instanceof Classifier && !(e instanceof Stereotype) && e.getName()) index.computeIfAbsent(e.getName()) { [] } << e
        e.getOwnedElement().each { c -> if (c instanceof UmlPackage || c instanceof Classifier) walk(c) }
    }

    def type(t) {
        if (!(t instanceof CharSequence)) return t
        def hit = made[t] ?: index[t]?.getAt(0)
        if (hit) return hit
        def dt = ef.createDataTypeInstance()
        dt.setName(t)
        dt.setOwner(types)
        made[t] = dt
    }

    def newPackage(owner, String name) { def p = ef.createPackageInstance(); p.setName(name); p.setOwner(owner); p }

    def cls(owner, String name, String doc, boolean remember = true) {
        def c = ef.createClassInstance()
        c.setName(name)
        c.setOwner(owner)
        if (doc) CoreHelper.setComment(c, doc)
        if (remember) made[name] = c
        c
    }

    def attr(owner, String vis, String name, t) {
        def a = ef.createPropertyInstance()
        a.setName(name)
        a.setType(type(t))
        a.setVisibility(visibility(vis))
        owner.getOwnedAttribute().add(a)
        a
    }

    def op(owner, String vis, String name, List params, ret = null) {
        def o = ef.createOperationInstance()
        o.setName(name)
        o.setVisibility(visibility(vis))
        owner.getOwnedOperation().add(o)
        (params.collect { n, t -> [n, t, ParameterDirectionKindEnum.IN] } + (ret ? [[null, ret, ParameterDirectionKindEnum.RETURN]] : [])).each { n, t, dir ->
            def p = ef.createParameterInstance()
            if (n) p.setName(n)
            p.setType(type(t))
            p.setDirection(dir)
            o.getOwnedParameter().add(p)
        }
        o
    }

    List compose(owner, target, String name, String mult) {
        def a = ef.createAssociationInstance()
        CoreHelper.setClientElement(a, owner)
        CoreHelper.setSupplierElement(a, target)
        a.setOwner(home)
        def e1 = CoreHelper.getFirstMemberEnd(a), e2 = CoreHelper.getSecondMemberEnd(a)
        def end = e1.getType()?.is(target) ? e1 : e2, other = end.is(e1) ? e2 : e1
        ModelHelper.setNavigable(end, true)
        ModelHelper.setNavigable(other, false)
        if (!end.getOwner().is(owner)) owner.getOwnedAttribute().add(end)
        end.setName(name)
        end.setVisibility(VisibilityKindEnum.PRIVATE)
        end.setAggregation(AggregationKindEnum.COMPOSITE)
        CoreHelper.setMultiplicity(mult, end)
        [a, owner, target]
    }

    List use(from, to, pkg = home) {
        def u = ef.createUsageInstance()
        CoreHelper.setClientElement(u, from)
        CoreHelper.setSupplierElement(u, to)
        u.setOwner(pkg)
        [u, from, to]
    }

    static visibility(String v) {
        [('+'): VisibilityKindEnum.PUBLIC, ('#'): VisibilityKindEnum.PROTECTED, ('~'): VisibilityKindEnum.PACKAGE, ('-'): VisibilityKindEnum.PRIVATE][v]
    }
}

new FlyweightImporter().run(Application.getInstance().getProject())
