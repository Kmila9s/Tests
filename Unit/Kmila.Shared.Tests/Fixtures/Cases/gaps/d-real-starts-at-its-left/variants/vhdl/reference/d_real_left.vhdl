-- v3.3.2 D (H6): an object declared without := starts at its type's 'left (LRM 6.4.2.3): real'left, the most negative
-- real, when unconstrained; the left bound of a real range, of a real subtype or of a floating type; the left bound of
-- an integer type. Kmila started every real at 0 and read an integer type as an opaque 32-bit vector.
package d_real_left_pkg is
  subtype prob_t is real range 0.25 to 1.0;
end package;

use work.d_real_left_pkg.all;
entity d_real_left is end;
architecture a of d_real_left is
  type my_real is range -1.0 to 1.0;
  type my_int is range -3 to 3;
  type my_down is range 7 downto 2;
  subtype down_t is real range 1.0 downto 0.0;
  signal r : real;
  signal r_in : real range 0.5 to 1.0;
  signal r_dn : real range 2.0 downto -2.0;
  signal r_pk : prob_t;
  signal r_dt : down_t;
  signal r_my : my_real;
  signal i_my : my_int;
  signal i_dn : my_down;
  signal sum : real := 0.0;
begin
  process
  begin
    wait for 5 ns;
    sum <= r_in + r_pk + r;
    i_my <= i_my + 1;
    i_dn <= i_dn - 1;
    wait;
  end process;
end;
