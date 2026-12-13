import com.nomagic.magicdraw.core.Application
import com.nomagic.magicdraw.openapi.uml.ModelElementsManager
import com.nomagic.magicdraw.openapi.uml.PresentationElementsManager
import com.nomagic.magicdraw.openapi.uml.SessionManager
import com.nomagic.magicdraw.properties.BooleanProperty
import com.nomagic.magicdraw.properties.PropertyID
import com.nomagic.magicdraw.properties.PropertyManager
import com.nomagic.magicdraw.uml.DiagramTypeConstants
import com.nomagic.magicdraw.uml.symbols.layout.Layouting
import com.nomagic.magicdraw.uml.symbols.paths.PathElement
import com.nomagic.magicdraw.uml.symbols.shapes.ShapeElement
import com.nomagic.uml2.ext.jmi.helpers.CoreHelper
import com.nomagic.uml2.ext.jmi.helpers.ModelHelper
import com.nomagic.uml2.ext.jmi.helpers.StereotypesHelper
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.AggregationKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Classifier
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Enumeration
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Package as UmlPackage
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.ParameterDirectionKindEnum
import com.nomagic.uml2.ext.magicdraw.classes.mdkernel.VisibilityKindEnum
import com.nomagic.uml2.ext.magicdraw.mdprofiles.Stereotype
import com.nomagic.uml2.ext.magicdraw.statemachines.mdbehaviorstatemachines.PseudostateKindEnum

import java.awt.Point
import java.awt.Rectangle

// MagicDraw macro: adds the State pattern (the Monstro boss) to the team model.
//
// It reuses the MonstroEnemy class the team model already has and creates only:
//   - package "State" with the BossPhase enum, the IMonstroState interface and the five concrete states
//     (MonstroWakingState, MonstroChasingState, MonstroJumpingState, MonstroLandingState, MonstroEnragedState)
//   - on MonstroEnemy: the State association, EnrageAt, BelowEnrageHealth, Airborne, Phase,
//     ChangeState(next), Act(world, target, dt) and a «create» link to the first state (Waking)
//   - the "Monstro fight" state machine (5 states, 7 transitions) in a "Busenu diagramos" package, with its own diagram
// and brings the model's other copies up to date with the code:
//   - every other MonstroEnemy gets the same members (State as a plain attribute)
//   - every Enemy gets Airborne, Phase and #Act(...), which the boss overrides
// The message at the end lists every change.
// The State frame is drawn to the right of everything on the open class diagram; drag it into place.
//
// How to run (Teamwork Cloud project):
//   1. Open the team class diagram (the one with the Facade and Bridge frames) so it is the active tab.
//   2. Containment tree: right-click the root model > Lock Elements for Edit Recursively.
//   3. Tools > Macros > Organize Macros > Create: language Groovy, file = this script. Run it.
//   4. Check the result; Edit > Undo (up to three times) reverts the whole macro. Then Commit Project (Ctrl+K).
//
// If the model has MonstroEnemy more than once, it uses the one drawn on the open diagram.
class StateImporter {
    static final Map<String, List<String>> ALIASES = [
        MonstroEnemy: ['MonstroEnemy', 'Monstro'],
        Enemy       : ['Enemy'],
        World       : ['World'],
        Player      : ['Player'],
        Vector2     : ['Vector2'],
        int         : ['int', 'Integer'],
        float       : ['float', 'Real', 'Float'],
        bool        : ['bool', 'boolean', 'Boolean'],
    ]

    static final List<List<String>> STATES = [
        // name, BossPhase literal, do-activity shown in the state machine, class comment
        ['MonstroWakingState', 'Waking', 'stand still, eyes closed',
         'Concrete State: has just been woken up by the players entering. Stands still for 1 s, then switches to Chasing.'],
        ['MonstroChasingState', 'Chasing', 'walk at the player, spit tears',
         'Concrete State: walks at the nearest player and spits at them for 2.5-3.5 s, then jumps. Enrages below half health.'],
        ['MonstroJumpingState', 'Jumping', 'fly to where the player stood, ring of tears on touchdown; cannot be hit in the air',
         'Concrete State: 1 s in the air towards where the player stood. Tears pass under it and touching it does not hurt. Fires a ring of tears on touchdown, then switches to Landing.'],
        ['MonstroLandingState', 'Landing', 'stand still and recover',
         'Concrete State: recovers from the jump, stands still for 0.6 s. Back to Chasing, or Enraged below half health.'],
        ['MonstroEnragedState', 'Enraged', 'bounce off walls, spit more and faster',
         'Concrete State: the second half of the fight. Bounces around the room shooting faster for 3.5-4.5 s, then jumps.'],
    ]

    Closure out = { String msg -> Application.getInstance().getGUILog().showMessage(msg) }

    def project, ef, pem, diagram
    Map<String, List> index = [:]
    Map<String, Object> found = [:]
    Map<String, Object> created = [:]
    List paths = []
    List<String> notes = []
    def parent, typesPkg, machineDiagram

    void run(project, diagram) {
        if (project == null) { out('Open the team project first.'); return }
        if (diagram == null) { out('Open the team class diagram (make it the active tab), then run the macro again.'); return }
        this.project = project
        this.diagram = diagram
        ef = project.getElementsFactory()
        pem = PresentationElementsManager.getInstance()

        indexModel()
        if (index['IMonstroState']) {
            out('IMonstroState is already in this project, so the State pattern looks added already. Nothing was changed.')
            return
        }
        ALIASES.keySet().each { k -> def e = lookup(k); if (e) found[k] = e }
        if (!found.MonstroEnemy) {
            out("Couldn't find MonstroEnemy (looked for ${ALIASES.MonstroEnemy.join(', ')}), so nothing was changed.\n" +
                'Add the name your model uses to ALIASES at the top of the macro and run it again.')
            return
        }
        parent = parentPackage()
        def locked = [diagram.getDiagram(), parent, found.MonstroEnemy].findAll { !it.isEditable() }
        if (locked) {
            out("These aren't locked for edit, so nothing was changed:\n  ${locked.collect { nameOf(it) }.join('\n  ')}\n" +
                'Right-click the root model in the Containment tree > Lock Elements for Edit Recursively, then run it again.')
            return
        }

        def sm = SessionManager.getInstance()
        sm.createSession(project, 'Add State pattern')
        try {
            def part = buildState()
            drawFrame(part)
            buildStateMachine()
            sm.closeSession(project)
        } catch (Throwable t) {
            sm.cancelSession(project)
            t.printStackTrace()
            out("Failed, nothing was changed: ${t}")
            return
        }
        try {
            if (machineDiagram) Layouting.layout(machineDiagram)
        } catch (Throwable t) {
            notes << "Couldn't lay out the state machine diagram (${t}); use Layout > Quick Diagram Layout on it."
        }
        try {
            sm.createSession(project, 'Remove duplicate State lines')
            int removed = paths.sum(0) { rel, c, s -> def extra = pathsOf(diagram, rel).drop(1); extra.each { pem.deletePresentationElement(it) }; extra.size() }
            sm.closeSession(project)
            if (removed) notes << "Removed ${removed} line(s) MagicDraw had drawn twice."
        } catch (Throwable t) {
            sm.cancelSession(project)
        }
        diagram.open()
        out("Added the State package under ${nameOf(parent)}, drew it to the right of this diagram, and added the " +
            "\"Monstro fight\" state machine diagram in the \"Busenu diagramos\" package.\n" +
            "Drag the State frame into place, check both diagrams, then Commit Project (Ctrl+K). " +
            "Edit > Undo (up to three times) reverts all of it.\n\n" + notes.join('\n'))
    }

    // ------------------------------------------------------------------ State

    Map buildState() {
        def pkg = newPackage(parent, 'State')
        def boss = found.MonstroEnemy

        def phase = ef.createEnumerationInstance()
        phase.setName('BossPhase')
        phase.setOwner(pkg)
        CoreHelper.setComment(phase, 'Which state the boss is in, as plain data for the snapshot, the renderer and the boss bar. ' +
            'None means "not a boss". The behaviour lives in the state classes, not here.')
        ['None', 'Waking', 'Chasing', 'Jumping', 'Landing', 'Enraged'].each { l ->
            def lit = ef.createEnumerationLiteralInstance(); lit.setName(l); phase.getOwnedLiteral().add(lit)
        }
        created.BossPhase = phase

        def state = ef.createInterfaceInstance()
        state.setName('IMonstroState')
        state.setOwner(pkg)
        state.setAbstract(true) // MagicDraw flags a classifier with abstract operations that isn't abstract itself
        created.IMonstroState = state
        CoreHelper.setComment(state, 'STATE pattern, the State: one phase of the Monstro fight. On Enter a state gives ' +
            'the boss its movement and attack strategies; on Update it decides when to switch to the next state.')
        attr(state, '+', 'Phase', 'BossPhase', [readOnly: true])
        attr(state, '+', 'Airborne', 'bool', [readOnly: true, init: 'false'])
        stateOps(state, true)

        def concrete = STATES.collect { name, literal, act, doc ->
            def c = newClass(pkg, name)
            CoreHelper.setComment(c, doc)
            realize(c, state)
            c
        }
        def (waking, chasing, jumping, landing, enraged) = concrete
        attr(waking, '+', 'Duration', 'float', [isStatic: true, readOnly: true, init: '1f'])
        attr(waking, '-', '_left', 'float')
        attr(chasing, '-', '_left', 'float')
        attr(jumping, '+', 'AirTime', 'float', [isStatic: true, readOnly: true, init: '1f'])
        attr(jumping, '+', 'JumpHeight', 'float', [isStatic: true, readOnly: true, init: '120f'])
        attr(jumping, '-', 'ringTears', 'int')
        attr(jumping, '-', 'ringSpeed', 'float')
        attr(landing, '+', 'Recovery', 'float', [isStatic: true, readOnly: true, init: '0.6f'])
        attr(landing, '-', '_left', 'float')
        attr(enraged, '-', '_left', 'float')
        concrete.each { attr(it, '+', 'Phase', 'BossPhase', [readOnly: true]) }
        attr(jumping, '+', 'Airborne', 'bool', [readOnly: true, init: 'true'])
        op(jumping, '+', 'MonstroJumpingState', [['ringTears', 'int'], ['ringSpeed', 'float']])
        concrete.each { stateOps(it, false) }

        // The Context: the team's MonstroEnemy, plus what the State pattern adds to it.
        assoc(pkg, boss, state, 'State', '+', AggregationKindEnum.COMPOSITE)
        addAttr(boss, '+', 'EnrageAt', 'float', [isStatic: true, readOnly: true, init: '0.5f'])
        addAttr(boss, '+', 'BelowEnrageHealth', 'bool', [readOnly: true])
        addAttr(boss, '+', 'Airborne', 'bool', [readOnly: true])
        addAttr(boss, '+', 'Phase', 'BossPhase', [readOnly: true])
        if (!boss.getOwnedOperation().any { it.getName() == 'MonstroEnemy' })
            op(boss, '+', 'MonstroEnemy', [['pos', 'Vector2'], ['floor', 'int']])
        op(boss, '+', 'ChangeState', [['next', 'IMonstroState']])
        op(boss, '#', 'Act', [['world', 'World'], ['target', 'Player', '0..1'], ['dt', 'float']])
        use(boss, waking, true)
        notes << "MonstroEnemy (${nameOf(boss)}): added State, EnrageAt, BelowEnrageHealth, Airborne, Phase, ChangeState and Act."

        // The model's other copies of MonstroEnemy and Enemy describe the same C# classes, so they get the same changes.
        (index['MonstroEnemy'] ?: []).findAll { !it.is(boss) }.each { patchMonstro(it) }
        (index['Enemy'] ?: []).each { patchEnemy(it) }

        [pkg: pkg, rows: [[state, phase], [waking, chasing, jumping], [landing, enraged]]]
    }

    // Another MonstroEnemy in the model (e.g. the full-code copy): same members, State as a plain attribute.
    void patchMonstro(m) {
        if (!m.isEditable()) { notes << "Not locked for edit, left as it was: ${nameOf(m)}"; return }
        addAttr(m, '+', 'EnrageAt', 'float', [isStatic: true, readOnly: true, init: '0.5f'])
        addAttr(m, '+', 'State', 'IMonstroState')
        addAttr(m, '+', 'BelowEnrageHealth', 'bool', [readOnly: true])
        addAttr(m, '+', 'Airborne', 'bool', [readOnly: true])
        addAttr(m, '+', 'Phase', 'BossPhase', [readOnly: true])
        ensureOp(m, '+', 'ChangeState', [['next', 'IMonstroState']])
        ensureOp(m, '#', 'Act', [['world', 'World'], ['target', 'Player', '0..1'], ['dt', 'float']])
        notes << "MonstroEnemy (${nameOf(m)}): added the same members (State as an attribute)."
    }

    // Enemy as the code has it now: virtual Airborne, Phase and Act for the boss to override.
    void patchEnemy(e) {
        if (!(e instanceof com.nomagic.uml2.ext.magicdraw.classes.mdkernel.Class)) return
        if (!e.isEditable()) { notes << "Not locked for edit, left as it was: ${nameOf(e)}"; return }
        def changes = []
        if (addAttr(e, '+', 'Airborne', 'bool', [readOnly: true])) changes << 'Airborne'
        if (addAttr(e, '+', 'Phase', 'BossPhase', [readOnly: true, init: 'None'])) changes << 'Phase'
        if (ensureOp(e, '#', 'Act', [['world', 'World'], ['target', 'Player', '0..1'], ['dt', 'float']])) changes << 'Act'
        if (changes) notes << "Enemy (${nameOf(e)}): ${changes.join(', ')}."
    }

    def ensureOp(owner, String vis, String name, List params) {
        owner.getOwnedOperation().any { it.getName() == name } ? null : op(owner, vis, name, params)
    }

    void stateOps(owner, boolean isAbstract) {
        op(owner, '+', 'Enter', [['boss', 'MonstroEnemy']], null, [isAbstract: isAbstract])
        op(owner, '+', 'Update', [['boss', 'MonstroEnemy'], ['dt', 'float']], null, [isAbstract: isAbstract])
    }

    // ---------------------------------------------------------- state machine

    void buildStateMachine() {
        def boss = found.MonstroEnemy
        def machine = ef.createStateMachineInstance()
        machine.setName('Monstro fight')
        // Easy to find in the Containment tree: a "Busenu diagramos" package next to the pattern packages.
        def home = parent.getOwner() instanceof UmlPackage && parent.getOwner().isEditable() ? parent.getOwner() : parent
        def folder = home.getOwnedElement().find { it instanceof UmlPackage && it.getName() == 'Busenu diagramos' } ?:
            newPackage(home, 'Busenu diagramos')
        machine.setOwner(folder)
        def region = machine.getRegion() ? machine.getRegion()[0] : null
        if (region == null) { region = ef.createRegionInstance(); machine.getRegion().add(region) }

        def initial = ef.createPseudostateInstance()
        initial.setKind(PseudostateKindEnum.INITIAL)
        region.getSubvertex().add(initial)
        def v = [:]
        STATES.each { name, literal, act, doc ->
            def s = ef.createStateInstance()
            s.setName(literal)
            region.getSubvertex().add(s)
            def b = ef.createOpaqueBehaviorInstance()
            b.setName(act)
            b.getBody().add(act)
            s.setDoActivity(b)
            CoreHelper.setComment(s, "Class ${name}")
            v[literal] = s
        }
        def transitions = []
        def go = { from, to, String guard ->
            def t = ef.createTransitionInstance()
            region.getTransition().add(t)
            t.setSource(from)
            t.setTarget(to)
            if (guard) {
                def c = ef.createConstraintInstance()
                t.getOwnedRule().add(c)
                def ex = ef.createOpaqueExpressionInstance()
                ex.getBody().add(guard)
                c.setSpecification(ex)
                t.setGuard(c)
            }
            transitions << t
        }
        go(initial, v.Waking, null)
        go(v.Waking, v.Chasing, 'after 1 s')
        go(v.Chasing, v.Jumping, 'after 2.5-3.5 s')
        go(v.Chasing, v.Enraged, 'HP < 50 %')
        go(v.Jumping, v.Landing, 'landed (1 s in the air)')
        go(v.Landing, v.Chasing, 'after 0.6 s and HP >= 50 %')
        go(v.Landing, v.Enraged, 'after 0.6 s and HP < 50 %')
        go(v.Enraged, v.Jumping, 'after 3.5-4.5 s')

        def d = ModelElementsManager.getInstance().createDiagram(DiagramTypeConstants.UML_STATECHART_DIAGRAM, machine)
        d.setName('Monstro fight')
        machineDiagram = project.getDiagram(d)
        machineDiagram.open()
        def shapes = [:]
        int x = 60
        ([initial] + v.values()).each { s -> shapes[s] = pem.createShapeElement(s, machineDiagram, false, new Point(x, 80)); x += 220 }
        transitions.each { t -> pem.createPathElement(t, shapes[t.getSource()], shapes[t.getTarget()]) }
    }

    // ----------------------------------------------------------------- drawing

    void drawFrame(Map part) {
        def bounds = diagram.getPresentationElements().collect { it.getBounds() }.findAll { it != null }
        int x = bounds ? bounds.collect { it.x + it.width }.max() + 150 : 50
        int y = bounds ? bounds.collect { it.y }.min() : 50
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
                def shape = pem.createShapeElement(el, frame, false, new Point(cx, cy))
                if (el.is(created.IMonstroState)) {
                    // Interfaces hide their attributes by default; Phase and Airborne are part of the State.
                    def props = new PropertyManager()
                    props.addProperty(new BooleanProperty(PropertyID.SUPPRESS_CLASS_ATTRIBUTES, false))
                    pem.setPresentationElementProperties(shape, props)
                }
                cx += sizes[r][i][0] + gapX
            }
            cy += sizes[r].collect { it[1] }.max() + gapY
        }
        paths.each { rel, client, supplier ->
            if (pathsOf(diagram, rel)) return
            def from = shapeOf(diagram, client), to = shapeOf(diagram, supplier)
            if (from && to) pem.createPathElement(rel, from, to)
            else notes << "Not drawn (not on this diagram): ${nameOf(client)} -> ${nameOf(supplier)}"
        }
    }

    // Rough [width, height] of a class box: about 5.6 px per character of its longest line, 13 px per member.
    List<Integer> estimate(el) {
        def attrs = el.getOwnedAttribute().findAll { it.getAssociation() == null }
        def ops = el.getOwnedOperation()
        def lits = el instanceof Enumeration ? el.getOwnedLiteral() : []
        def typeName = { t -> t?.getName() ?: '' }
        def lines = [el.getName()] + lits.collect { it.getName() } +
            attrs.collect { a -> "+${a.getName()} : ${typeName(a.getType())}${a.getDefaultValue() ? ' = ' + a.getDefaultValue().getValue() : ''}" } +
            ops.collect { o ->
                def ps = o.getOwnedParameter()
                def ins = ps.findAll { it.getDirection() != ParameterDirectionKindEnum.RETURN }.collect { "${it.getName()} : ${typeName(it.getType())}" }
                "+${o.getName()}( ${ins.join(', ')} )"
            }
        int w = Math.max(140, (int) (lines.collect { it.length() }.max() * 5.6) + 30)
        int h = 40 + 13 * (attrs.size() + ops.size() + lits.size()) + (attrs || lits ? 18 : 0) + (ops ? 18 : 0)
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

    // With several classes of one name, prefer the one drawn on the open diagram.
    def lookup(String key) {
        for (String name : ALIASES[key] ?: [key]) {
            def hits = index[name]
            if (!hits) continue
            def drawn = hits.find { shapeOf(diagram, it) != null }
            if (hits.size() > 1 && key == 'MonstroEnemy')
                notes << "The model has ${hits.size()} '${name}' classes; used ${nameOf(drawn ?: hits[0])}${drawn ? ' (the one on this diagram)' : ''}."
            return drawn ?: hits[0]
        }
        null
    }

    // Next to the other pattern packages: the package that holds Facade (or MonstroEnemy's package).
    def parentPackage() {
        def facade = index['DungeonFacade']?.find { true }
        def home = facade ? facade.getOwner() : found.MonstroEnemy.getOwner()
        (!home.is(project.getPrimaryModel()) && home.getOwner() instanceof UmlPackage) ? home.getOwner() : home
    }

    def type(String name) {
        if (created[name]) return created[name]
        if (found[name]) return found[name]
        def hit = lookup(name)
        if (hit) return (found[name] = hit)
        // The "Types" package the Facade/Bridge macro made, never a (read-only) profile package.
        if (typesPkg == null)
            typesPkg = parent.getOwnedElement().find { it instanceof UmlPackage && it.getName() == 'Types' } ?: newPackage(parent, 'Types')
        def dt = ef.createDataTypeInstance()
        dt.setName(name)
        dt.setOwner(typesPkg)
        notes << "Created type ${name} in ${nameOf(typesPkg)} (not found in the model)."
        created[name] = dt
    }

    def newPackage(owner, String name) {
        def p = ef.createPackageInstance(); p.setName(name); p.setOwner(owner); p
    }

    def newClass(pkg, String name) {
        def c = ef.createClassInstance(); c.setName(name); c.setOwner(pkg)
        created[name] = c
    }

    def addAttr(owner, String vis, String name, String typeName, Map o = [:]) {
        owner.getOwnedAttribute().any { it.getName() == name } ? null : attr(owner, vis, name, typeName, o)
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
        if (ret) param(op, null, ret, ParameterDirectionKindEnum.RETURN, null)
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
        u.setOwner(to.getOwner())
        if (create) {
            def st = StereotypesHelper.getStereotype(project, 'Create', null)
            if (st) StereotypesHelper.addStereotype(u, st) else u.setName('create')
        }
        paths << [u, from, to]
    }

    static VisibilityKindEnum visibility(String v) {
        v == '+' ? VisibilityKindEnum.PUBLIC : v == '#' ? VisibilityKindEnum.PROTECTED
            : v == '~' ? VisibilityKindEnum.PACKAGE : VisibilityKindEnum.PRIVATE
    }

    static String nameOf(e) {
        try { e.getQualifiedName() ?: e.getHumanName() } catch (Throwable ignored) { e.getHumanName() }
    }
}

def activeProject = Application.getInstance().getProject()
new StateImporter().run(activeProject, activeProject?.getActiveDiagram())
